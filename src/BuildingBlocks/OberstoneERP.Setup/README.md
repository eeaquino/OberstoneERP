# OberstoneERP.Setup

Infrastructure-independent setup API and persistence boundary. The host implements authenticated `IRequestScope`, module-assembly/scoped `IModuleStore<TModule>`, transaction/outbox persistence, and centralized Problem Details translation for `ApiException` (`Status`, `Code`, `Message`, optional `Field`). No host or other implementation-module references.

`SetupModel.Configure` maps application-assigned UUIDs, tenant/company scope, concurrency version and audit fields without provider-specific SQL types or inactive-row query filters. The host applies its provider GUID convention. Each module adds its own business indexes/constraints.

`Api.RequireVersion` accepts exactly one strong quoted canonical positive Int64 ETag. HTTP optional surrounding spaces/tabs are accepted; weak tags, wildcard, lists, duplicates, signs, leading zeroes and overflow are rejected. Missing header gives 428, malformed header 400, stale version 412. `Api.SetEtag` writes invariant quoted versions.

Pagination helpers normalize page/page size; `Api.PageOffset` rejects overflow. Fetch a stably ordered query (including an Id tie breaker) with `Skip(Api.PageOffset(page, size)).Take(Api.PageSize(size) + 1)`, then use `Api.Page(fetched, page, size)` for items/has-more metadata. DTO projection and tenant/company filters remain the owning module's responsibility.

`Api.NewEntity` initializes UUIDv7, authenticated scope and UTC audit/version. `Api.Changed` rejects mismatched/empty scope and invalid/overflow versions before mutation, then advances version and modification audit. No API idempotency abstraction is introduced: durable host adapters own receipt storage and transaction coordination.

Build and run the dependency-free regression executable:

```powershell
dotnet build src/BuildingBlocks/OberstoneERP.Setup/OberstoneERP.Setup.csproj
dotnet run --project src/BuildingBlocks/OberstoneERP.Setup/Tests/OberstoneERP.Setup.Tests.csproj
```

The regression suite checks API helpers and EF model metadata only. It never accesses a database and does not claim provider transaction integration coverage.
