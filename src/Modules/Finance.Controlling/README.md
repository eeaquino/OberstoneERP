# Financial dimension setup owner

Owns existing CostCenter, ProfitCenter and InternalOrder masters; external tenant/company/site/currency references remain scalar IDs. All Controlling legacy external navigations/FKs were removed, retaining scalar values and same-owner relationships. Finance.Common is transitional base/enums only; no external owner tables are queried.

Host composition: reference Finance.Controlling and Finance.Controlling.Contracts; explicitly discover `FinanceControllingModule` assembly; call `AddControllingSetup()` and `AddControllingSetupEntities(model)`. Register `ControllingScopeReferenceHandler` and `ControllingCurrencyReferenceHandler` individually with stable consumer name **Finance.Controlling**. The latter consumes Currency only from Finance.Common bootstrap snapshots. Both use transactionally unique durable handler/event receipts and full monotonic reference snapshots; tombstones cannot be resurrected by stale delivery.

For each `/api/v1/finance/{cost-centers|profit-centers|internal-orders}`:
- GET collection, `/{Id}`, `/options`, `/hydrate?Ids=...`: bounded stable code/ID pages (maximum 100), dependent site/parent/currency filters, effectivity, inactive and archived saved-ID hydration, selection/readiness diagnostics, source versions/observed times, audit, allowed actions. Options never label unknown evidence selectable.
- POST collection, PUT `/{Id}`, DELETE `/{Id}`: normalized code reservation including archived records, authenticated scope/actor, owner reference validation, hierarchy/cycle/parent eligibility and archive dependency guards. PUT/DELETE require a single strong `If-Match: "version"` (428 missing, 412 stale). POST returns 201 + Location + ETag; writes return normalized DTOs. Archive is a versioned tombstone, not physical deletion.
- GET `/metadata`: field constraints/defaults, exact command permissions, enums, lookup URLs and unsupported operational features.
- POST `/validate`: read-authorized dry run returns field-level readiness issues without effects.
- POST `/reference-bootstrap`: bounded scoped page of full snapshots, including tombstones, with **new event IDs and unchanged source versions**; requires `setup.bootstrap` plus `finance.dimensions.read`. Repeat paged snapshots plus delta replay around concurrent catalog changes; no claim of a global consistent snapshot.

Permissions: `finance.dimensions.read/create/update/archive`; no request audit/scope fields. Internal orders additionally require active tenant-global currency projection evidence. Parent/site/cost-center dependencies must be active, same scope and cover the child's `[from,to)` interval. Unknown evidence blocks saves/readiness. Operational balances, budgets and status workflows are not editable here.

Reference eligibility changes advance affected master versions and publish invalidation snapshots inside the handler transaction, deduplicated with receipts. Event `IsActive` is conservative selectable owner evidence (master active/posting plus known active scope/currency); an unknown existing master reference bootstrap never creates fake downstream readiness. Background invalidation uses UTC audit and a null modified actor (system change), not a payload-supplied user.

Published immutable `DimensionReferenceChangedV1`: `Erp.Finance.Controlling.DimensionReferenceChanged.v1`, schema version 1; requested envelope and full scalar identity/status/effectivity/parent snapshot. All master mutations use the same `WriteAsync` boundary with `SaveChangesAsync` and `PublishAsync`, never post-commit publication. Host adapter supplies real durable transactional outbox and API idempotency; no host/shared/schema/application database changes were made by this owner.

Run standalone acceptance console (no VSTest):

```powershell
dotnet build src/Modules/Finance.Controlling/Finance.Controlling.csproj
dotnet build src/Modules/Finance.Controlling.Contracts/Finance.Controlling.Contracts.csproj
dotnet run --project src/Modules/Finance.Controlling/Tests/Controlling.Tests.csproj
```

Tests use disposable in-memory **relational SQLite**, EF 10.0.9 and explicitly pinned SQLitePCLRaw.bundle_e_sqlite3 2.1.13. Verify production-provider migration/concurrency and host authentication/discovery/outbox integration separately before deployment; no application database was opened.
