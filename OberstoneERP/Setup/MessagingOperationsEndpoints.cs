using System.Security.Cryptography;
using System.IO.Compression;
using System.Text.Json;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Anoi.ModuleMessenger.Storage;
using FastEndpoints;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class MessagingQuery
{
    public string? Continuation { get; set; }
    public int PageSize { get; set; } = 25;
    public bool SystemWide { get; set; }
}
public sealed record MessagingPermissionsMetadata(IReadOnlyList<string> RequiredPermissions);
public sealed record MessagingCapabilities(string ReadPermission, string RequeuePermission, string SystemAdminPermission,
    bool CanRequeue, int MaximumScanRows, int MaximumPageSize, bool RawPayloadAvailable, bool RequiresIdempotencyKey);
public sealed record MessagingMessageDto(Guid EventId, string EventName, int EventVersion, DateTimeOffset CreatedAt,
    string State, int RetryCount, bool HasError, bool HasLease, DateTimeOffset? LeaseExpiresAt, bool CanRequeue);
public sealed record MessagingDeadLettersDto(IReadOnlyList<MessagingMessageDto> Items, bool HasMore, string? Continuation,
    MessagingCapabilities Capabilities);
public sealed record MessagingCounts(int Published, int Pending, int DeadLetter, int Leased, int RetryScheduled);
public sealed record MessagingConsumerDto(string ConsumerName, long Watermark, long Lag, DateTimeOffset UpdatedAt);
public sealed record MessagingSystemDto(long EventLogHead, IReadOnlyList<MessagingConsumerDto> Consumers, bool ConsumersTruncated,
    IReadOnlyList<RootConsumerDeliveryHealth>? Delivery = null);
public sealed record MessagingStatusDto(string CountScope, MessagingCounts Counts, bool HasMore, string? Continuation,
    MessagingSystemDto? System, MessagingCapabilities Capabilities);
public sealed record MessagingEventDto(Guid EventId, MessagingMessageDto? Outbox, bool InEventLog, long? SequenceNumber,
    string DeliverySemantics, MessagingCapabilities Capabilities);
public sealed record MessagingRequeueDto(Guid EventId, string State, string CorrelationId, Guid AuditId);

/// <summary>Root-owned infrastructure audit; model registration is an explicit composition-root responsibility.</summary>
public sealed class MessagingRequeueAudit
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public string TraceId { get; set; } = "";
    public string IdempotencyKeyDigest { get; set; } = "";
    public int PreviousRetryCount { get; set; }
}
public static class MessagingOperationsModel
{
    public static ModelBuilder AddMessagingOperationsModel(this ModelBuilder model)
    {
        var audit = model.Entity<MessagingRequeueAudit>();
        audit.ToTable("__Setup_MessagingRequeueAudit");
        audit.HasKey(x => x.Id);
        audit.Property(x => x.TraceId).HasMaxLength(256).IsRequired();
        audit.Property(x => x.IdempotencyKeyDigest).HasMaxLength(64).IsRequired();
        audit.HasIndex(x => new { x.TenantId, x.CompanyId, x.EventId });
        return model;
    }
}

// These endpoints belong to ROOT: package infrastructure reads are not cross-module business queries.
internal sealed class MessagingOperations(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection,
    RootDurableDeliveryDriver? delivery = null)
{
    internal const string Read = "setup.messaging.read";
    internal const string Requeue = "setup.messaging.requeue";
    internal const string SystemAdmin = "setup.messaging.system-admin";
    internal const int MaximumScan = 1000;
    private readonly IDataProtector cursor = protection.CreateProtector("OberstoneERP.Setup.Messaging.Scan.v1");
    internal void AuthorizeRead()
    {
        Api.RequirePermission(scope, Read);
        _ = scope.TenantId; _ = scope.CompanyId; _ = scope.UserId;
    }
    internal MessagingCapabilities Capabilities() => new(Read, Requeue, SystemAdmin, scope.HasPermission(Requeue),
        MaximumScan, 100, false, true);
    private sealed record ScanCursor(string Kind, Guid Tenant, Guid Company, int Offset);
    private int Offset(string? value, string kind)
    {
        if (value is null) return 0;
        if (value.Length > 4096) throw InvalidCursor();
        try
        {
            var decoded = JsonSerializer.Deserialize<ScanCursor>(cursor.Unprotect(value));
            if (decoded is null || decoded.Kind != kind || decoded.Tenant != scope.TenantId ||
                decoded.Company != scope.CompanyId || decoded.Offset < 0) throw InvalidCursor();
            return decoded.Offset;
        }
        catch (CryptographicException) { throw InvalidCursor(); }
        catch (JsonException) { throw InvalidCursor(); }
    }
    private static ApiException InvalidCursor() => new(400, "InvalidContinuation", "Continuation is invalid for this operation and actor scope.");
    private string Next(string kind, int offset, int consumed)
    {
        if ((long)offset + consumed > int.MaxValue) throw InvalidCursor();
        return cursor.Protect(JsonSerializer.Serialize(new ScanCursor(kind, scope.TenantId, scope.CompanyId, offset + consumed)));
    }
    // Bounded client-side ROOT-contract JSON decoding, never provider-specific JSON SQL.
    // Duplicate case-insensitive scope properties are invalid, rather than first/last-value authorization.
    private enum Visibility { Own, Outside, Unknown }
    private Visibility Visible(byte[] payload, string eventName)
    {
        try
        {
            // Package 1.0.1 stores GZip JSON, not raw UTF-8. Bound decompression to avoid poison/bomb allocations.
            if (payload.Length > 1024 * 1024) return Visibility.Unknown;
            using var input = new MemoryStream(payload, writable: false);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var decoded = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = gzip.Read(buffer, 0, buffer.Length)) != 0)
            {
                if (decoded.Length + read > 1024 * 1024) return Visibility.Unknown;
                decoded.Write(buffer, 0, read);
            }
            using var json = JsonDocument.Parse(decoded.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
            if (json.RootElement.ValueKind != JsonValueKind.Object) return Visibility.Unknown;
            var tenants = json.RootElement.EnumerateObject().Where(x => x.Name.Equals("TenantId", StringComparison.OrdinalIgnoreCase)).ToArray();
            var companies = json.RootElement.EnumerateObject().Where(x => x.Name.Equals("CompanyId", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (tenants.Length != 1 || tenants[0].Value.ValueKind != JsonValueKind.String ||
                !tenants[0].Value.TryGetGuid(out var tenant) || tenant == Guid.Empty) return Visibility.Unknown;
            // A proven other tenant is always hidden, even if its company/remaining JSON is invalid.
            if (tenant != scope.TenantId) return Visibility.Outside;
            if (companies.Length != 1 || companies[0].Value.ValueKind != JsonValueKind.String ||
                !companies[0].Value.TryGetGuid(out var company)) return Visibility.Unknown;
            if (company == scope.CompanyId) return Visibility.Own;
            if (company != Guid.Empty) return Visibility.Outside;
            var kinds = json.RootElement.EnumerateObject().Where(x => x.Name.Equals("Kind", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (kinds.Length != 1 || kinds[0].Value.ValueKind != JsonValueKind.String) return Visibility.Unknown;
            var kind = kinds[0].Value.GetString();
            if (eventName == "Erp.Finance.Common.BootstrapReferenceChanged.V1" && kind is "Tenant" or "Currency")
                return Visibility.Own;
            if (eventName == "Erp.Inventory.Common.InventoryReferenceChanged.V1")
            {
                if (kind == "Uom") return Visibility.Own;
                var items = json.RootElement.EnumerateObject().Where(x => x.Name.Equals("ItemId", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (kind == "Conversion" && (items.Length == 0 || (items.Length == 1 && items[0].Value.ValueKind == JsonValueKind.Null)))
                    return Visibility.Own;
            }
            return Visibility.Unknown;
        }
        catch (JsonException) { return Visibility.Unknown; }
        catch (InvalidDataException) { return Visibility.Unknown; }
        catch (IOException) { return Visibility.Unknown; }
    }
    private void RequireVisible(byte[] payload, string name)
    {
        var visibility = Visible(payload, name);
        if (visibility == Visibility.Outside) throw NotFound();
        if (visibility == Visibility.Unknown)
            throw new ApiException(422, "UnknownMessageScope", "The encoded event does not have a recognized valid tenant/company scope.");
    }
    private static ApiException NotFound() => new(404, "MessageNotFound", "The event was not found in the current scope.");
    private static bool Requeueable(OutboxMessage x) => x.IsDeadLetter && !x.IsPublished && x.LeaseOwner is null && x.LeaseExpiresAt is null;
    private static MessagingMessageDto Message(OutboxMessage x, bool canRequeue) => new(x.Id, x.EventName, x.EventVersion,
        x.CreatedAt, x.IsPublished ? "Published" : x.IsDeadLetter ? "DeadLetter" : x.LeaseOwner is not null ? "Leased" :
        x.LeaseExpiresAt > DateTimeOffset.UtcNow ? "RetryScheduled" : "Pending", x.RetryCount,
        x.LastError is not null, x.LeaseOwner is not null, x.LeaseExpiresAt, canRequeue && Requeueable(x));
    internal async Task<MessagingDeadLettersDto> DeadLetters(MessagingQuery request, CancellationToken ct)
    {
        AuthorizeRead();
        if (request.SystemWide) throw new ApiException(400, "ScopedOperation", "Dead-letter listing is always actor scoped.");
        var start = Offset(request.Continuation, "deadletters");
        var rows = await db.Set<OutboxMessage>().AsNoTracking().Where(x => x.IsDeadLetter && !x.IsPublished)
            .OrderBy(x => x.Id).Skip(start).Take(MaximumScan).ToListAsync(ct);
        var capabilities = Capabilities();
        var result = new List<MessagingMessageDto>();
        var consumed = 0;
        foreach (var row in rows)
        {
            consumed++;
            if (Visible(row.Payload, row.EventName) == Visibility.Own) result.Add(Message(row, capabilities.CanRequeue));
            if (result.Count == Api.PageSize(request.PageSize)) break;
        }
        var more = consumed < rows.Count || rows.Count == MaximumScan;
        return new(result, more, more ? Next("deadletters", start, consumed) : null, capabilities);
    }
    internal async Task<MessagingStatusDto> Status(MessagingQuery request, CancellationToken ct)
    {
        AuthorizeRead();
        if (request.SystemWide) Api.RequirePermission(scope, SystemAdmin);
        var start = Offset(request.Continuation, request.SystemWide ? "system-status" : "status");
        var rows = await db.Set<OutboxMessage>().AsNoTracking().OrderBy(x => x.Id).Skip(start).Take(MaximumScan).ToListAsync(ct);
        var own = request.SystemWide ? rows : rows.Where(x => Visible(x.Payload, x.EventName) == Visibility.Own).ToList();
        var now = DateTimeOffset.UtcNow;
        var counts = new MessagingCounts(own.Count(x => x.IsPublished), own.Count(x => !x.IsPublished && !x.IsDeadLetter),
            own.Count(x => !x.IsPublished && x.IsDeadLetter), own.Count(x => !x.IsPublished && x.LeaseOwner is not null),
            own.Count(x => !x.IsPublished && !x.IsDeadLetter && x.LeaseOwner is null && x.LeaseExpiresAt > now));
        MessagingSystemDto? system = null;
        if (request.SystemWide)
        {
            var head = await db.Set<EventLogPosition>().AsNoTracking().Where(x => x.Id == 1)
                .Select(x => (long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct) ?? 0;
            var consumers = await db.Set<ConsumerOffset>().AsNoTracking().OrderBy(x => x.ConsumerName).Take(MaximumScan)
                .Select(x => new { x.ConsumerName, x.LastProcessedSequenceNumber, x.UpdatedAt }).ToListAsync(ct);
            system = new(head, consumers.Select(x => new MessagingConsumerDto(x.ConsumerName, x.LastProcessedSequenceNumber,
                Math.Max(0, head - x.LastProcessedSequenceNumber), x.UpdatedAt)).ToArray(), consumers.Count == MaximumScan,
                delivery is null ? null : await delivery.ReadHealthAsync(ct));
        }
        var more = rows.Count == MaximumScan;
        var kind = request.SystemWide ? "system-status" : "status";
        return new(request.SystemWide ? "SystemScanWindow" : "ActorScanWindow", counts, more,
            more ? Next(kind, start, rows.Count) : null, system, Capabilities());
    }
    internal async Task<MessagingEventDto> Event(Guid id, CancellationToken ct)
    {
        AuthorizeRead();
        var row = await db.Set<OutboxMessage>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        var log = await db.Set<EventLog>().AsNoTracking().SingleOrDefaultAsync(x => x.EventId == id, ct);
        if (row is null && log is null) throw NotFound();
        if (row is not null) RequireVisible(row.Payload, row.EventName);
        if (log is not null) RequireVisible(log.Payload, log.EventName);
        var capabilities = Capabilities();
        return new(id, row is null ? null : Message(row, capabilities.CanRequeue), log is not null, log?.SequenceNumber,
            "AtLeastOnce; event-log presence does not prove consumer business effects completed.", capabilities);
    }
    internal async Task<MessagingRequeueDto> RequeueEvent(Guid id, IOutboxAdminStorage storage,
        HttpContext http, ILogger logger, CancellationToken ct)
    {
        AuthorizeRead();
        Api.RequirePermission(scope, Requeue);
        // Refuse standalone storage transactions: mutation + audit + root request receipt must share the outer tx.
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Messaging requeue requires the ROOT write middleware transaction.");
        var row = await db.Set<OutboxMessage>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) throw NotFound();
        RequireVisible(row.Payload, row.EventName);
        if (!Requeueable(row)) throw new ApiException(409, "MessageNotRequeueable", "Only an unpublished, unleased dead letter can be requeued.");
        if (!await storage.RequeueAsync(id, ct))
            throw new ApiException(409, "MessageStateChanged", "The dead letter changed state; reload before retrying.");
        var audit = new MessagingRequeueAudit
        {
            Id = Guid.CreateVersion7(), EventId = id, TenantId = scope.TenantId, CompanyId = scope.CompanyId,
            UserId = scope.UserId, RequestedAt = DateTimeOffset.UtcNow, TraceId = http.TraceIdentifier,
            IdempotencyKeyDigest = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(http.Request.Headers["Idempotency-Key"].ToString()))),
            PreviousRetryCount = row.RetryCount
        };
        db.Set<MessagingRequeueAudit>().Add(audit);
        await db.SaveChangesAsync(ct);
        // Log records an attempted transaction; durable audit/request receipt establish whether it committed.
        logger.LogInformation("Messaging requeue staged TraceId={TraceId} EventId={EventId} ActorKey={ActorKey} AuditId={AuditId}",
            http.TraceIdentifier, id, $"{scope.TenantId}/{scope.CompanyId}/{scope.UserId}", audit.Id);
        return new(id, "Pending", http.TraceIdentifier, audit.Id);
    }
}

public sealed class MessagingStatusEndpoint(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection,
    RootDurableDeliveryDriver? delivery = null)
    : Endpoint<MessagingQuery, MessagingStatusDto>
{
    public override void Configure()
    {
        Get("/api/v1/setup/messaging/status");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([MessagingOperations.Read])));
    }
    public override async Task HandleAsync(MessagingQuery r, CancellationToken ct) =>
        await Send.OkAsync(await new MessagingOperations(db, scope, protection, delivery).Status(r, ct), ct);
}
public sealed class MessagingDeadLettersEndpoint(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection)
    : Endpoint<MessagingQuery, MessagingDeadLettersDto>
{
    public override void Configure()
    {
        Get("/api/v1/setup/messaging/deadletters");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([MessagingOperations.Read])));
    }
    public override async Task HandleAsync(MessagingQuery r, CancellationToken ct) =>
        await Send.OkAsync(await new MessagingOperations(db, scope, protection).DeadLetters(r, ct), ct);
}
public sealed class MessagingEventStatusEndpoint(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection)
    : EndpointWithoutRequest<MessagingEventDto>
{
    public override void Configure()
    {
        Get("/api/v1/setup/messaging/events/{EventId:guid}");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([MessagingOperations.Read])));
    }
    public override async Task HandleAsync(CancellationToken ct) =>
        await Send.OkAsync(await new MessagingOperations(db, scope, protection).Event(Route<Guid>("EventId"), ct), ct);
}
public sealed class MessagingRequeueEndpoint(OberstoneDbContext db, IRequestScope scope, IDataProtectionProvider protection,
    IOutboxAdminStorage storage, ILogger<MessagingRequeueEndpoint> logger) : EndpointWithoutRequest<MessagingRequeueDto>
{
    public override void Configure()
    {
        Post("/api/v1/setup/messaging/events/{EventId:guid}/requeue");
        Options(x => x.WithMetadata(new MessagingPermissionsMetadata([MessagingOperations.Read, MessagingOperations.Requeue])));
    }
    public override async Task HandleAsync(CancellationToken ct) =>
        await Send.OkAsync(await new MessagingOperations(db, scope, protection).RequeueEvent(Route<Guid>("EventId"), storage, HttpContext, logger, ct), ct);
}
