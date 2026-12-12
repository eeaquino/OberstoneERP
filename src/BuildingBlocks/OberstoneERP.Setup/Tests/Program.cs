using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Primitives;
using OberstoneERP.Setup;

// Dependency-free executable regression suite. No host, database or EF InMemory provider.
var assertions = 0;
void Check(bool condition, string message)
{
    assertions++;
    if (!condition) throw new Exception(message);
}
void Failure(Action action, int status, string code)
{
    try { action(); throw new Exception($"Expected API failure {code}."); }
    catch (ApiException ex) { Check(ex.Status == status && ex.Code == code, $"Unexpected failure: {ex.Status}/{ex.Code}"); }
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); throw new Exception($"Expected {typeof(T).Name}."); }
    catch (T) { assertions++; }
}
HttpContext Context(params string[] values)
{
    var context = new DefaultHttpContext();
    if (values.Length != 0) context.Request.Headers["If-Match"] = new StringValues(values);
    return context;
}

Failure(() => Api.RequireVersion(Context(), 1), 428, "if_match_required");
foreach (var invalid in new[] { "", " ", "1", "*", "W/\"1\"", "w/\"1\"", "\"0\"", "\"-1\"", "\"+1\"", "\"01\"", "\"1.0\"", "\" 1\"", "\"1 \"", "\"1\",\"2\"", "\"9223372036854775808\"", "\"١\"", "\"\"", "\"1\"\r\n" })
    Failure(() => Api.RequireVersion(Context(invalid), 1), 400, "invalid_if_match");
Failure(() => Api.RequireVersion(Context("\"1\"", "\"1\""), 1), 400, "invalid_if_match");
Failure(() => Api.RequireVersion(Context("\"2\""), 1), 412, "version_conflict");
Api.RequireVersion(Context("\"1\""), 1);
Api.RequireVersion(Context(" \t\"1\"\t "), 1);
Api.RequireVersion(Context("\"9223372036854775807\""), long.MaxValue);
Throws<ArgumentOutOfRangeException>(() => Api.RequireVersion(Context("\"1\""), 0));
var etag = Context();
var originalCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
    Api.SetEtag(etag, 123);
    Check(etag.Response.Headers.ETag == "\"123\"", "ETag must be invariant and quoted.");
}
finally { CultureInfo.CurrentCulture = originalCulture; }
Throws<ArgumentOutOfRangeException>(() => Api.SetEtag(etag, -1));

Check(Api.NormalizeCode("  aBc  ") == "ABC", "Code trim/case.");
Check(Api.NormalizeCode("abc", 3) == "ABC", "Boundary length.");
Failure(() => Api.NormalizeCode(null!), 400, "code_required");
Failure(() => Api.NormalizeCode(" \t"), 400, "code_required");
Failure(() => Api.NormalizeCode("abcd", 3), 400, "code_too_long");
Throws<ArgumentOutOfRangeException>(() => Api.NormalizeCode("x", 0));
Check(Api.PageSize(0) == 25 && Api.PageSize(-1) == 25 && Api.PageSize(101) == 100 && Api.PageSize(1) == 1, "Page sizes.");
Check(Api.PageNumber(-1) == 1 && Api.PageNumber(2) == 2, "Page numbers.");
Check(Api.PageOffset(2, 25) == 25 && Api.PageOffset(0, 0) == 0, "Page offsets.");
Failure(() => Api.PageOffset(int.MaxValue, 100), 400, "page_out_of_range");
var page = Api.Page(Enumerable.Range(1, 26).ToArray(), 0, 0);
Check(page.Page == 1 && page.PageSize == 25 && page.Items.Count == 25 && page.HasMore, "Lookahead metadata.");
Check(!Api.Page(Array.Empty<int>(), 1, 10).HasMore, "Empty page.");
Throws<ArgumentOutOfRangeException>(() => new PageResult<int>([], 0, 25, false));
Throws<ArgumentOutOfRangeException>(() => new PageResult<int>([], 1, 0, false));
Throws<ArgumentNullException>(() => new PageResult<int>(null!, 1, 25, false));

var scope = new Scope(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), true);
Api.RequirePermission(scope, "setup.write");
Failure(() => Api.RequirePermission(scope with { Allowed = false }, "setup.write"), 403, "permission_denied");
var entity = new Row();
var before = DateTimeOffset.UtcNow;
Api.NewEntity(entity, scope);
Check(entity.Id != Guid.Empty && entity.Id.ToString()[14] == '7', "UUIDv7.");
Check(entity.TenantId == scope.TenantId && entity.CompanyId == scope.CompanyId && entity.Version == 1 && entity.IsActive, "Initial scope/state.");
Check(entity.CreatedAt >= before && entity.CreatedAt == entity.ModifiedAt && entity.CreatedAt.Offset == TimeSpan.Zero, "Initial UTC audit.");
Check(entity.CreatedBy == scope.UserId && entity.ModifiedBy == scope.UserId, "Initial audit user.");
var created = entity.CreatedAt;
var updatedScope = scope with { UserId = Guid.NewGuid() };
Api.Changed(entity, updatedScope);
Check(entity.Version == 2 && entity.ModifiedBy == updatedScope.UserId && entity.CreatedAt == created && entity.CreatedBy == scope.UserId, "Change audit/version.");
Failure(() => Api.Changed(entity, scope with { CompanyId = Guid.NewGuid() }), 404, "not_found");
Check(entity.Version == 2, "Scope rejection must not mutate.");
Failure(() => Api.NewEntity(new Row(), scope with { TenantId = Guid.Empty }), 403, "invalid_scope");
Failure(() => Api.Changed(entity, scope with { UserId = Guid.Empty }), 403, "invalid_scope");
entity.Version = long.MaxValue;
Failure(() => Api.Changed(entity, scope), 409, "invalid_version");
Check(entity.Version == long.MaxValue, "Version overflow must not mutate.");
entity.Version = 0;
Failure(() => Api.Changed(entity, scope), 409, "invalid_version");

var model = new ModelBuilder();
SetupModel.Configure(model.Entity<Row>(), "Rows");
var mapping = model.Model.FindEntityType(typeof(Row))!;
Check(mapping.GetTableName() == "Rows", "Table mapping.");
Check(mapping.FindPrimaryKey()!.Properties.Single().Name == nameof(Row.Id), "Primary key.");
Check(mapping.FindProperty(nameof(Row.Id))!.ValueGenerated == ValueGenerated.Never, "Application IDs.");
Check(mapping.FindProperty(nameof(Row.Version))!.IsConcurrencyToken, "Version concurrency.");
Check(mapping.GetIndexes().Any(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { "TenantId", "CompanyId" })), "Scope index.");
Check(mapping.FindProperty(nameof(Row.CreatedAt))!.ClrType == typeof(DateTimeOffset), "Provider neutral audit.");
Check(mapping.GetDeclaredQueryFilters().Count() == 0, "Do not hide inactive hydration rows.");
Throws<ArgumentOutOfRangeException>(() => new ApiException(200, "bad", "bad"));
Throws<ArgumentException>(() => new ApiException(400, "", "bad"));
Throws<ArgumentException>(() => new ApiException(400, "bad", ""));
var failure = new ApiException(422, "invalid", "Public message", "Code");
Check(failure.Message == "Public message" && failure.Field == "Code" && failure.Status == 422 && failure.Code == "invalid", "Problem details metadata.");
Check(new ValidationIssue("Code", "required", "Required").Severity == "Error", "Validation default severity.");
Console.WriteLine($"PASS: {assertions} assertions; ETags, authorization/scope, pagination, audit/version, EF metadata. No database accessed.");

sealed class Row : SetupEntity;
sealed record Scope(Guid TenantId, Guid CompanyId, Guid UserId, bool Allowed) : IRequestScope
{
    public bool HasPermission(string permission) => Allowed;
}
