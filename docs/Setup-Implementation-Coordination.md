# Setup implementation coordination (working specification)

The approved plan is being implemented. This file coordinates parallel work; it is not the final API guide.

## Shared building block

Project: `src/BuildingBlocks/OberstoneERP.Setup/OberstoneERP.Setup.csproj`, namespace `OberstoneERP.Setup`. It references FastEndpoints 8.1.0, Microsoft.EntityFrameworkCore 10.0.9, and messaging Contracts 1.0.1 (not messenger EF/DI). Modules may reference this shared infrastructure-independent API/persistence abstraction.

- `IRequestScope`: Guid TenantId, Guid CompanyId, Guid UserId; bool HasPermission(string permission). Claims are authenticated; no tenant/company override in request bodies.
- `IModuleStore<TModule>` (TModule is a public marker class in owning implementation assembly): `IQueryable<T> Query<T>() where T:class`; `void Add<T>(T entity) where T:class`; `void Remove<T>(T entity) where T:class`; `Task<TResult> WriteAsync<TResult>(Func<CancellationToken,Task<TResult>> action, CancellationToken ct=default)`; `Task PublishAsync(IIntegrationEvent message, CancellationToken ct=default)`; `Task SaveChangesAsync(CancellationToken ct=default)`. Host enforces owned-assembly access and implements transaction+outbox. PublishAsync is legal only inside WriteAsync. Modules use their own entities/projections only.
- `SetupEntity`: Guid Id, TenantId, CompanyId; long Version=1; DateTimeOffset CreatedAt, ModifiedAt; Guid CreatedBy, ModifiedBy; bool IsActive=true. New module-owned setup/projection entities may inherit it; existing master entities retain existing identities and receive Version in BaseEntity.
- `SetupModel.Configure<T>(EntityTypeBuilder<T>, string tableName) where T:SetupEntity` configures key/scope/version as concurrency token plus reasonable audit fields; module adds its own indexes/constraints.
- `ApiException(int status, string code, string message, string? field=null)` is translated centrally to Problem Details.
- `Api.RequirePermission(IRequestScope scope,string permission)` throws 403.
- `Api.RequireVersion(HttpContext context,long current)` requires strong `If-Match: "<version>"`, missing 428/stale 412.
- `Api.SetEtag(HttpContext,long version)`.
- `Api.NormalizeCode(string value,int maxLength=50)` trim uppercase, required, size check.
- `Api.PageSize(int requested)` defaults 25 if <=0, caps 100.
- `Api.NewEntity(SetupEntity entity,IRequestScope scope)` sets UUIDv7/scopes/audit/version; `Api.Changed(SetupEntity entity,IRequestScope scope)` advances version/audit.
- `PageResult<T>(IReadOnlyList<T> Items,int Page,int PageSize,bool HasMore)` (page>=1; stable order + Id tie breaker).
- `ValidationIssue(string Field,string Code,string Message,string Severity="Error")`.
- `ValidationResult(bool IsReady,IReadOnlyList<ValidationIssue> Issues)`.
- `ReferenceState(string Status,long SourceVersion,DateTimeOffset? ObservedAt)`.

Endpoints use FastEndpoints classes or shared generic endpoint base; no direct DbContext injection. Namespace/project references must not point to host or other implementation modules. Host authorization fallback requires authenticated users. Each endpoint checks relevant command-specific permission. Standard GET page/search/options/by-ID hydration, DTOs only, never raw EF objects.

## Existing entities

`Finance.Common.Entities.BaseEntity` will receive `long Version` concurrency field. Existing constructors/audit setters are implemented by owning module code (CreatedAt uses UTC DateTime). Released data immutable. No generic PATCH of cost balances or legacy GL fields.

## Domain contracts/projects

Each domain agent creates publisher-owned `*.Contracts` projects as needed with only messaging Contracts dependency. Stable EventName and minimal scalar payloads, EventId/Timestamp/TenantId/CompanyId/Id/Version required. Source project may reference its own contracts and other publishers' contracts, not implementations. Host references contract/implementation assemblies and registers concrete handlers by stable consumer name.

To reduce parallel coupling, domain agents must notify parent of new event shapes/consumed shapes and create a `SetupRegistration.cs` in their module exposing:
- `Add[Owner]Setup(IServiceCollection)` for services;
- `Add[Owner]SetupEntities(ModelBuilder)` for new own tables/projections;
- public marker `[Owner]Module`;
- list of concrete handlers and consumer names in completion notes.

Do not edit host Program/OberstoneDbContext/solution/csproj; parent integrates. Module csproj owned by domain agent may be edited. Do not run database update, EnsureCreated against application DB, or seeding of actual user DB. Test-only disposable DB allowed.

## Parallel boundaries

- Foundation building block: shared setup project only, no domain/host changes.
- Scope+inventory catalogs: Finance.Common setup and Inventory.Common setup + respective Contracts; no item module changes.
- Items: Inventory.Items (existing model independence, setup endpoints/projections) + Inventory.Items.Contracts; no shared catalogs or host edits.
- Accounting: ChartOfAccounts setup and new Finance.ItemAccounting + Contracts; no Items edits.
- Parent: host composition/auth/store/migration tooling, full legacy EF model repair and integration tests; manufacturing starts after the first slice infrastructure is ready.

## Reliability

Reference projections upsert full snapshots with source versions and tombstones, preserving inactive rows. Idempotent upsert must ignore stale events. For stateful side effects, use durable per-handler event dedup receipts in the same local transaction. Unknown references block readiness. Accounting mapping/release must never query another owner's tables. Durable operation tracking and API idempotency will be supplied by parent/common adapters, not in-memory state.
