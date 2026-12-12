using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.Common.Setup;

/// <summary>Source-only authoritative stream. The coordinator, not this exporter, holds the durable gate/snapshot.</summary>
public sealed class FinanceCommonFrozenReferenceExporter(IModuleStore<FinanceCommonModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Finance.Common";
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[]
    {
        typeof(BootstrapReferenceChangedV1), typeof(ScopeReferenceChangedV1)
    });

    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken cancellationToken)
    {
        Validate(request, writer);
        var ct = cancellationToken;
        await Page(store.Query<Tenant>().IgnoreQueryFilters().Where(x => x.Id == request.TenantId), request, writer,
            x => new BootstrapReferenceChangedV1
            {
                EventId = Guid.Empty, TenantId = x.Id, Id = x.Id, Version = x.Version, Kind = "Tenant",
                Code = x.Code, Name = x.Name, IsActive = x.IsActive, IsDeleted = false,
                TimeZoneId = x.TimeZoneId, Locale = x.Locale, Timestamp = Stamp(x.ModifiedAt ?? x.CreatedAt)
            }, x => x.Id, x => x.Version, "Tenant", ct);
        await Page(store.Query<Currency>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer,
            x => new BootstrapReferenceChangedV1
            {
                EventId = Guid.Empty, TenantId = x.TenantId, Id = x.Id, Version = x.Version, Kind = "Currency",
                Code = x.Code, Name = x.Name, IsActive = x.IsActive, IsDeleted = x.IsDeleted,
                Symbol = x.Symbol, DecimalPlaces = x.DecimalPlaces, Timestamp = Stamp(SourceTime(x))
            }, x => x.Id, x => x.Version, "Currency", ct);
        await Page(store.Query<Company>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer,
            x => new ScopeReferenceChangedV1
            {
                EventId = Guid.Empty, TenantId = x.TenantId, CompanyId = x.Id, Id = x.Id, Version = x.Version,
                Kind = "Company", Code = x.Code, Name = x.Name, IsActive = x.IsActive, IsDeleted = x.IsDeleted,
                CurrencyId = x.DefaultCurrencyId, Timestamp = Stamp(SourceTime(x))
            }, x => x.Id, x => x.Version, "Company", ct);
        await Page(store.Query<Site>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer,
            x => new ScopeReferenceChangedV1
            {
                EventId = Guid.Empty, TenantId = x.TenantId, CompanyId = x.CompanyId, Id = x.Id, Version = x.Version,
                Kind = "Site", Code = x.Code, Name = x.Name, IsActive = x.IsActive, IsDeleted = x.IsDeleted,
                TimeZoneId = x.TimeZoneId, Timestamp = Stamp(SourceTime(x))
            }, x => x.Id, x => x.Version, "Site", ct);
    }

    private void Validate(FrozenExportRequest request, IFrozenReferenceWriter writer)
    {
        ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(writer);
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty ||
            request.TenantId == Guid.Empty || request.GenerationId == Guid.Empty || request.ClaimNumber <= 0 ||
            request.ChunkSize is < 1 or > 100)
            throw new ApiException(422, "InvalidFrozenExport", "A trusted, correctly owned frozen export identity and chunk size 1..100 are required.");
    }

    private static async Task Page<T>(IQueryable<T> source, FrozenExportRequest request, IFrozenReferenceWriter writer,
        Func<T, IIntegrationEvent> factory, Func<T, Guid> id, Func<T, long> version, string kind, CancellationToken ct) where T : class
    {
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = source.AsNoTracking();
            if (after is Guid cursor) query = query.Where(x => EF.Property<Guid>(x, "Id").CompareTo(cursor) > 0);
            var rows = await query.OrderBy(x => EF.Property<Guid>(x, "Id")).Take(request.ChunkSize).ToListAsync(ct);
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                if (id(row) == Guid.Empty || version(row) <= 0)
                    throw new InvalidOperationException($"Authoritative {kind} has an unknown identity/source version; backfill must precede export.");
                await writer.WriteAsync(factory(row), $"{kind}/{id(row):N}", version(row), ct);
            }
            if (rows.Count < request.ChunkSize) break;
            after = id(rows[^1]);
        }
    }
    private static DateTime SourceTime(BaseEntity entity) => entity.DeletedAt ?? entity.ModifiedAt ?? entity.CreatedAt;
    private static DateTimeOffset Stamp(DateTime time) => new(DateTime.SpecifyKind(time, DateTimeKind.Utc));
}
