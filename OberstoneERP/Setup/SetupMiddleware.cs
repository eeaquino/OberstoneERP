using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Problem Details mapping outside the transactional response buffer.</summary>
public sealed class SetupExceptionMiddleware(RequestDelegate next, ILogger<SetupExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (ApiException error) { await WriteProblem(context, error.Status, error.Code, error.Message, error.Field); }
        catch (DbUpdateConcurrencyException) { await WriteProblem(context, 412, "ConcurrencyConflict", "Reload the record before retrying."); }
        catch (DbUpdateException error)
        {
            logger.LogWarning(error, "Setup database write rejected; correlation {Correlation}", context.TraceIdentifier);
            await WriteProblem(context, 409, "DatabaseConstraintConflict", "The change conflicts with an existing record or reference.");
        }
        catch (Exception error)
        {
            logger.LogError(error, "Setup request failed; correlation {Correlation}", context.TraceIdentifier);
            await WriteProblem(context, 500, "UnexpectedError", "The request failed. Use the correlation ID when requesting assistance.");
        }
    }
    private static async Task WriteProblem(HttpContext context, int status, string code, string message, string? field = null)
    {
        if (context.Response.HasStarted) throw new InvalidOperationException("Cannot replace an already-started response.");
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { type = $"urn:oberstone:error:{code}", title = code, status, detail = message,
            code, field, correlationId = context.TraceIdentifier }), context.RequestAborted);
    }
}

/// <summary>One owner write + outbox + persisted HTTP result in one database transaction.</summary>
public sealed class SetupWriteMiddleware(RequestDelegate next)
{
    private const int MaximumBody = 1024 * 1024;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string ComputeRequestHash(HttpRequest request, byte[] body) => Hash(JsonSerializer.Serialize(new
    {
        Query = request.QueryString.Value, request.ContentType, IfMatch = request.Headers.IfMatch.ToString(),
        BodyDigest = Convert.ToHexString(SHA256.HashData(body))
    }));
    private static bool ReadOnlyPost(PathString path) => new[] { "/hydrate", "/validate", "/preview", "/resolve", "/estimate", "/explosion", "/where-used", "/impact", "/required-permissions" }
        .Any(suffix => path.Value?.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) == true);

    public async Task InvokeAsync(HttpContext context, OberstoneDbContext db)
    {
        var method = context.Request.Method;
        if (context.User.Identity?.IsAuthenticated != true || !context.Request.Path.StartsWithSegments("/api/v1") ||
            (method != "POST" && method != "PUT" && method != "PATCH" && method != "DELETE") || (method == "POST" && ReadOnlyPost(context.Request.Path)))
        { await next(context); return; }
        var scope = context.RequestServices.GetRequiredService<IRequestScope>();
        SetupRequestReceipt? saved = null;
        string? keyHash = null, routeHash = null, requestHash = null;
        var keyValues = context.Request.Headers["Idempotency-Key"];
        if (method == "POST" && (keyValues.Count != 1 || string.IsNullOrWhiteSpace(keyValues[0])))
            throw new ApiException(428, "IdempotencyKeyRequired", "Mutating POST requests require an Idempotency-Key header.");
        if (keyValues.Count > 1 || keyValues.FirstOrDefault()?.Length > 200)
            throw new ApiException(400, "InvalidIdempotencyKey", "Supply one Idempotency-Key of at most 200 characters.");
        if (keyValues.Count == 1 && !string.IsNullOrWhiteSpace(keyValues[0]))
        {
            context.Request.EnableBuffering();
            using var memory = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await context.Request.Body.ReadAsync(buffer, context.RequestAborted)) != 0)
            {
                if (memory.Length + read > MaximumBody) throw new ApiException(413, "RequestTooLarge", "The maximum setup request size is 1 MiB.");
                await memory.WriteAsync(buffer.AsMemory(0, read), context.RequestAborted);
            }
            context.Request.Body.Position = 0;
            routeHash = Hash($"{method}:{context.Request.Path.Value}");
            keyHash = Hash(keyValues[0]!);
            requestHash = ComputeRequestHash(context.Request, memory.ToArray());
            saved = await db.Set<SetupRequestReceipt>().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId &&
                x.UserId == scope.UserId && x.RouteHash == routeHash && x.KeyHash == keyHash, context.RequestAborted);
            if (saved is not null) { await Replay(context, saved, requestHash); return; }
        }
        var original = context.Response.Body;
        await using var response = new MemoryStream();
        context.Response.Body = response;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, context.RequestAborted);
            await next(context);
            if (context.Response.StatusCode >= 400)
            {
                await transaction.RollbackAsync(context.RequestAborted);
            }
            else
            {
                if (keyHash is not null)
                {
                    if (response.Length > MaximumBody) throw new ApiException(413, "ResponseTooLarge", "The idempotent setup response exceeds 1 MiB.");
                    db.Add(new SetupRequestReceipt
                    {
                        TenantId = scope.TenantId, CompanyId = scope.CompanyId, UserId = scope.UserId, RouteHash = routeHash!, KeyHash = keyHash,
                        RequestHash = requestHash!, StatusCode = context.Response.StatusCode, ContentType = context.Response.ContentType ?? "application/json",
                        ResponseBody = Encoding.UTF8.GetString(response.ToArray()), Etag = context.Response.Headers.ETag.FirstOrDefault(),
                        Location = context.Response.Headers.Location.FirstOrDefault(), CreatedAt = DateTimeOffset.UtcNow,
                        RequiredPermissionsJson = JsonSerializer.Serialize(context.Items["SetupRequiredPermissions"] as HashSet<string> ?? [])
                    });
                    await db.SaveChangesAsync(context.RequestAborted);
                }
                await transaction.CommitAsync(context.RequestAborted);
            }
        }
        catch (DbUpdateException) when (keyHash is not null)
        {
            // Losing concurrent requests roll back all effects; replay only a proven committed result.
            db.ChangeTracker.Clear();
            saved = await db.Set<SetupRequestReceipt>().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId &&
                x.UserId == scope.UserId && x.RouteHash == routeHash && x.KeyHash == keyHash, context.RequestAborted);
            if (saved is null) throw;
            context.Response.Body = original;
            context.Response.Clear();
            await Replay(context, saved, requestHash!);
            return;
        }
        finally { context.Response.Body = original; }
        response.Position = 0;
        await response.CopyToAsync(original, context.RequestAborted);
    }

    private static async Task Replay(HttpContext context, SetupRequestReceipt saved, string requestHash)
    {
        var scope = context.RequestServices.GetRequiredService<IRequestScope>();
        foreach (var permission in JsonSerializer.Deserialize<string[]>(saved.RequiredPermissionsJson) ?? [])
            Api.RequirePermission(scope, permission);
        if (saved.RequestHash != requestHash) throw new ApiException(409, "IdempotencyKeyConflict", "This key was already used with different request content.");
        context.Response.StatusCode = saved.StatusCode;
        context.Response.ContentType = saved.ContentType;
        context.Response.Headers["Idempotent-Replay"] = "true";
        if (saved.Etag is not null) context.Response.Headers.ETag = saved.Etag;
        if (saved.Location is not null) context.Response.Headers.Location = saved.Location;
        await context.Response.WriteAsync(saved.ResponseBody, context.RequestAborted);
    }
}
