using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace OberstoneERP.Setup;

public static class Api
{
    public static void RequirePermission(IRequestScope scope, string permission)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        if (!scope.HasPermission(permission))
            throw new ApiException(403, "permission_denied", "You do not have permission to perform this action.");
    }

    /// <summary>Requires exactly one strong, canonical positive Int64 version ETag.</summary>
    public static void RequireVersion(HttpContext context, long current)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(current);
        if (!context.Request.Headers.TryGetValue("If-Match", out var values))
            throw new ApiException(428, "if_match_required", "A strong If-Match version ETag is required.", "If-Match");
        if (values.Count != 1 || !TryReadVersion(values[0], out var requested))
            throw new ApiException(400, "invalid_if_match", "If-Match must contain a single strong quoted positive version, for example \"1\".", "If-Match");
        if (requested != current)
            throw new ApiException(412, "version_conflict", "The record has changed. Reload it before retrying.", "If-Match");
    }

    private static bool TryReadVersion(string? header, out long version)
    {
        version = 0;
        if (header is null) return false;
        var value = header.AsSpan().Trim(" \t".AsSpan());
        if (value.Length < 3 || value[0] != '"' || value[^1] != '"') return false;
        var digits = value[1..^1];
        if (digits[0] is < '1' or > '9') return false;
        foreach (var digit in digits)
            if (digit is < '0' or > '9') return false;
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out version) && version > 0;
    }

    public static void SetEtag(HttpContext context, long version)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        context.Response.Headers.ETag = "\"" + version.ToString(CultureInfo.InvariantCulture) + "\"";
    }

    public static string NormalizeCode(string value, int maxLength = 50)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        if (string.IsNullOrWhiteSpace(value))
            throw new ApiException(400, "code_required", "Code is required.", "Code");
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length > maxLength)
            throw new ApiException(400, "code_too_long", $"Code must contain at most {maxLength} characters.", "Code");
        return normalized;
    }

    public static int PageSize(int requested) => requested <= 0 ? 25 : Math.Min(requested, 100);
    public static int PageNumber(int requested) => Math.Max(requested, 1);

    /// <summary>Checked offset suitable for IQueryable.Skip; rejects unrepresentable offsets.</summary>
    public static int PageOffset(int page, int pageSize)
    {
        var offset = (long)(PageNumber(page) - 1) * PageSize(pageSize);
        if (offset > int.MaxValue)
            throw new ApiException(400, "page_out_of_range", "The requested page is too large.", "Page");
        return (int)offset;
    }

    /// <summary>Create metadata from a stable query fetched with Take(PageSize + 1).</summary>
    public static PageResult<T> Page<T>(IReadOnlyList<T> fetched, int page, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(fetched);
        var size = PageSize(pageSize);
        return new PageResult<T>(fetched.Take(size).ToArray(), PageNumber(page), size, fetched.Count > size);
    }

    public static void NewEntity(SetupEntity entity, IRequestScope scope)
    {
        ArgumentNullException.ThrowIfNull(entity);
        RequireValidScope(scope);
        var now = DateTimeOffset.UtcNow;
        entity.Id = Guid.CreateVersion7();
        entity.TenantId = scope.TenantId;
        entity.CompanyId = scope.CompanyId;
        entity.Version = 1;
        entity.CreatedAt = entity.ModifiedAt = now;
        entity.CreatedBy = entity.ModifiedBy = scope.UserId;
    }

    public static void Changed(SetupEntity entity, IRequestScope scope)
    {
        ArgumentNullException.ThrowIfNull(entity);
        RequireValidScope(scope);
        if (entity.TenantId != scope.TenantId || entity.CompanyId != scope.CompanyId)
            throw new ApiException(404, "not_found", "The record was not found in the current scope.");
        if (entity.Version <= 0 || entity.Version == long.MaxValue)
            throw new ApiException(409, "invalid_version", "The record version cannot be advanced.");
        entity.Version++;
        entity.ModifiedAt = DateTimeOffset.UtcNow;
        entity.ModifiedBy = scope.UserId;
    }

    private static void RequireValidScope(IRequestScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (scope.TenantId == Guid.Empty || scope.CompanyId == Guid.Empty || scope.UserId == Guid.Empty)
            throw new ApiException(403, "invalid_scope", "An authenticated tenant, company and user scope is required.");
    }
}
