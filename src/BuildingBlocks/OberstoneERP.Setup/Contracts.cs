using Anoi.ModuleMessenger.Contracts;

namespace OberstoneERP.Setup;

/// <summary>Authenticated claim-derived scope; never sourced from a request body.</summary>
public interface IRequestScope
{
    Guid TenantId { get; }
    Guid CompanyId { get; }
    Guid UserId { get; }
    bool HasPermission(string permission);
}

/// <summary>
/// Infrastructure-owned persistence boundary. The adapter enforces module ownership and scope.
/// WriteAsync commits business changes and outbox atomically; PublishAsync is legal only within it.
/// TModule is a public marker in the owning implementation assembly.
/// </summary>
public interface IModuleStore<TModule> where TModule : class
{
    IQueryable<T> Query<T>() where T : class;
    void Add<T>(T entity) where T : class;
    void Remove<T>(T entity) where T : class;
    Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default);
    Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Page metadata. Queries must use stable ordering with an Id tie breaker.</summary>
public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, bool HasMore)
{
    public IReadOnlyList<T> Items { get; init; } = Items ?? throw new ArgumentNullException(nameof(Items));
    public int Page { get; init; } = Page >= 1 ? Page : throw new ArgumentOutOfRangeException(nameof(Page));
    public int PageSize { get; init; } = PageSize >= 1 ? PageSize : throw new ArgumentOutOfRangeException(nameof(PageSize));
}

public sealed record ValidationIssue(string Field, string Code, string Message, string Severity = "Error");
public sealed record ValidationResult(bool IsReady, IReadOnlyList<ValidationIssue> Issues);
public sealed record ReferenceState(string Status, long SourceVersion, DateTimeOffset? ObservedAt);
