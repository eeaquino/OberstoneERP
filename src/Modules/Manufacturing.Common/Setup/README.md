# Manufacturing.Common setup owner

## Composition

- Owner marker: `ManufacturingCommonModule`.
- Service registration: `AddManufacturingCommonSetup(IServiceCollection)`.
- Local projection registration: `AddManufacturingCommonSetupEntities(ModelBuilder)` (existing catalog configurations are still applied from this owner's assembly).
- Actual handlers, stable consumer **Manufacturing.Common**: `ManufacturingScopeReferenceHandler` consumes `ScopeReferenceChangedV1`; `ManufacturingUomReferenceHandler` consumes the full `InventoryReferenceChangedV1` Uom snapshots only; `ManufacturingCurrencyReferenceHandler` consumes tenant-global `BootstrapReferenceChangedV1` Currency snapshots for the explicit cost-rate extension.
- Authoritative existing entity identities are reused. `Finance.Common` remains a shared base/EF convention dependency; `Inventory.Common` implementation dependency is removed. Tenant/company/site legacy navigation properties remain binary/source compatible but owner mappings explicitly ignore them, creating no cross-owner FKs.

## API

All routes start `/api/v1`. Catalog roots: `work-centers`, `resources`, `resource-groups`, `capabilities`, `operation-masters`, `manufacturing-calendars`.

Each root exposes:

- `GET /`: bounded search (Search, Page, PageSize, IncludeInactive); stable Code + Id sorting.
- `GET /options`: compact active entries with selection eligibility and source reference versions/observed timestamps. `GET /{id}` returns complete bounded definition, audit and ETag.
- `POST /hydrate`: 1–100 IDs, preserves inactive historical selections, scoped compact DTOs only.
- `GET /metadata`: supported fields, defaults, limits, enum values, actions, permissions and lookup URLs.
- `POST /`: create, 201 + Location + ETag. `PUT /{id}`: complete owned master field replacement, 200 + ETag.
- `POST /{id}/deactivate`: historical identity retained, full inactive snapshot published.
- `POST /validate`, `POST /{id}/validate`: dry-run create/update validation, no tracked entity mutations or publication.
- `POST /reference-snapshots`: bounded Page/PageSize owner bootstrap, including inactive and legacy tombstoned entries. Fresh EventId, unchanged source Version.

Nested `PUT` collection maintenance:

- `/resources/{id}/group-memberships`
- `/resources/{id}/capabilities`
- `/manufacturing-calendars/{id}/shifts`
- `/manufacturing-calendars/{id}/exceptions`
- `/manufacturing-calendars/{id}/assignments`

Collections are complete replacement, at most 100 per section. Omitted/empty child Id creates a UUIDv7 identity. Existing owned IDs update; omission removes a child. Association IDs, shift codes and exception business dates are stable child identity keys: keep the existing ID for that key; remove and create in separate aggregate versions to redirect the identity. Unknown IDs fail. Every child mutation requires and advances the parent ETag and publishes a complete parent snapshot. All business changes and publications run in the shared owner's `WriteAsync` transaction/outbox, including owner exports. The host's durable idempotency middleware applies mutations.

Permissions: `Manufacturing.Common.Read`, `.Maintain`, `.Deactivate`, `.Activate` (reactivation through PUT), `.Export`. No tenant/company/user/audit scope accepted from request bodies.

## Domain policy

- Codes normalize uppercase; scoped unique TenantId + CompanyId + Code reserves deactivated identities.
- Active company/site and canonical tenant-global UOM evidence is required; unknown/inactive projections cannot claim eligibility. Resource/group UOM is required; capability/operation UOM optional. Legacy UOM display columns are copied from canonical owner evidence, never used as identity. Legacy rows lacking canonical capacity UOM are explicitly nonselectable until repaired via API.
- Catalog SiteId is immutable after creation: create a new identity rather than silently invalidate existing memberships/references.
- Work center/resource groups and operation default work center must be active and site compatible. Filters reject incompatible/inactive parents instead of silently returning misleading selections.
- Resource capacity, efficiency, utilization, concurrency and time/proficiency/value precision are bounded to mapped storage precision. Operational cost rates cannot be written here.
- Shift days are canonical unique 0–6; times use whole-minute precision, unequal endpoints. Overnight shifts wrap correctly; overlaps across day/week boundaries fail. Net working minutes are derived server-side.
- Calendar exceptions are unique per business date; partial days require both times; closed-day factors are zero.
- Calendar target assignments use `[EffectiveFrom,EffectiveTo)` and reject equal-priority overlapping intervals, including other active calendars and reactivation. Shared Serializable writes are required for concurrent range validation; supported-server concurrency remains an integration test gate.
- Calendars define setup, not a finite-capacity scheduler. Empty calendars can be maintained as catalog identities but do not establish operational available working hours. No automatic target/calendar inheritance or capacity/timing effects are fabricated.

## Contract and recovery

`ManufacturingReferenceChangedV1` has stable EventName `Erp.Manufacturing.Common.ManufacturingReferenceChanged.V1`. Kind is WorkCenter/Resource/ResourceGroup/Capability/OperationMaster/Calendar. All scalar defaults and applicable membership/capability/shift/exception/assignment collections are complete replacements, including inactive/tombstone status. Consumers must replace collections and ignore stale/equal versions. Resource memberships/capabilities are owned by the Resource aggregate; calendar assignments/shifts/exceptions by Calendar. Source versions advance when these child definitions change.

Scope/UOM handlers use monotonic full-snapshot durable upserts with immutable identity scopes and retained tombstones. No non-idempotent downstream side effects or publications occur in those handlers. On concurrent upsert, host transactional retry/redelivery and database key/version concurrency protect identity.

Existing data requires controlled owner export while delta replay remains enabled. Page exports are **not** a cross-page frozen snapshot: concurrent code changes can move pagination. Quiesce writes during initial export, or repeat a complete pass after cutover while replay continues; monotonic complete snapshots make repeat delivery safe. Projection rebuild must use a new/rebuilt consumer and an owner export rather than pretending prior consumer watermarks populate a cleared projection. No DB seeding/backfill/update is performed by this implementation.

## Verification and limits

A standalone executable under this owner's Tests directory exercises a disposable in-memory **relational SQLite** connection, not EF InMemory and not an application database. It verifies owner model isolation, scoped reads, full snapshot ordering, dependent query translation, optimistic ETags, uniqueness, child versions, shift overlap, calendar filtering, inactive hydration, owner bootstrap and business/outbox rollback. It does not prove host middleware/reliable messenger behavior or SQL Server/PostgreSQL/MySQL isolation/collision semantics. Those production-provider, authorization and durable idempotency gates belong to host integration.

The later explicit nominal cost-rate extension is documented in the owner [cost-rate API notes](<src/Modules/Manufacturing.Common/Setup/CostRates.md>). It approves immutable nominal hourly configuration rates, not execution/posted financial costs or approved standard costs. No production dispatch, stock movements, GL effects, purchasing eligibility, finite scheduling or cross-owner use locks are claimed.
