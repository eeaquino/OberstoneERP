# Explicit manufacturing nominal cost-rate catalog

`/api/v1/manufacturing-cost-rates` is the authoritative owner API for newly configured nominal hourly Labor, Machine and Overhead rates. It is **not** a reinterpretation, migration, approved projection or writer of legacy `Resource.HourlyCostRate`.

## Contracts and registration

- Dedicated complete snapshot: `ManufacturingCostRateChangedV1`, EventName `Erp.Manufacturing.Common.ManufacturingCostRateChanged.V1`.
- Exact scalar envelope: EventId, Timestamp, TenantId, CompanyId, Id, Version; TargetKind, TargetId, RateKind, CurrencyId, AmountPerHour, EffectiveFrom, EffectiveTo, Status, IsActive; optional CorrelationId/CausationId.
- TargetKind: WorkCenter, ResourceGroup, Resource. RateKind: Labor, Machine, Overhead. Status: Draft, Approved, Archived.
- Rate Id identifies an immutable economic definition after approval. Version is an application-managed concurrency/source token, not a business version label. Clone creates a distinct rate-version Id and preserves `ClonedFromId` locally.
- `AddManufacturingCommonSetup` also registers `ManufacturingCostRateService`; `AddManufacturingCommonSetupEntities` maps rate, tuple guard and currency-reference tables.
- Third concrete handler: `ManufacturingCurrencyReferenceHandler` consumes tenant-global `BootstrapReferenceChangedV1` Currency full snapshots, stable consumer **Manufacturing.Common**. No query to another owner's currency/master tables.

## API and authorization

- `GET /`: bounded search by target code/name, rate kind, currency code/name; TargetKind, TargetId, RateKind, CurrencyId, Status and EffectiveDate filters. Stable target-kind/id + rate-kind/currency + effective-from + Id sorting.
- `GET /options`: approved active snapshots only, with explicit `IsSelectable`, current target/company/currency eligibility and exact observed reference evidence. A later currency/target deactivation makes the entry nonselectable; it never rewrites approved economic fields.
- `GET /{id}`: complete scalar/audit DTO, ETag, target and currency hydration, current readiness diagnostics.
- `POST /hydrate`: 1–100 IDs, including archived/inactive historical selections; unknown/wrong-scope IDs do not leak data.
- `GET /metadata`: target/rate/status codes, required fields, lengths/precision, half-open effectivity, allowed transitions, permissions and authoritative lookup URLs.
- `POST /`: create draft, 201 + Location + ETag. `PUT /{id}`: edit draft fields, 200 + ETag.
- `POST /validate`, `POST /{id}/validate`: unsaved create/draft-update validation, no writes/publication. Existing approved/archived update validation explicitly reports immutability; detail exposes historical eligibility.
- `POST /{id}/approve`: synchronous owner-local approval and full outbox snapshot, 200 + ETag. Approval is not an approved standard cost or a cross-owner readiness saga.
- `POST /{id}/archive`, `DELETE /{id}`: versioned tombstone, never hard-delete. Economic fields remain unchanged.
- `POST /{id}/clone`: source If-Match required, 201 + new draft Location/ETag. Copying an already approved interval exposes an overlap diagnostic; edit the new draft's applicability before approval.
- `POST /reference-snapshots`: bounded Page/PageSize export, all Draft/Approved/Archived snapshots with fresh EventIds and unchanged source versions. Same quiesce/repeat-with-delta cutover policy as other owner catalog exports.

Read/metadata/validate/hydrate use `Manufacturing.Common.Read`. Draft maintenance and clone use `.Maintain`; approval uses `.Activate`; approved archival requires `.Maintain` and `.Activate`; export uses `.Export`. Every existing mutation requires a strong quoted If-Match ETag. Host durable scoped idempotency middleware applies mutation routes.

## Validation and atomicity

- Explicit target and currency IDs, no tenant/company/audit override. Active own scoped target and company evidence required for draft save. Clone can retain historical target references, but approval cannot accept them while inactive.
- Draft may retain unknown or inactive currency references to show remediation; it is always `IsActive=false`, `IsSelectable=false`. Approval requires observed active tenant-global currency with precision. Source-version/observed timestamps are exposed, including site eligibility. Approval permanently captures approving actor/time and the exact validated currency, target, company and optional site versions; later archival/reference changes retain this historical approval evidence.
- AmountPerHour is nonnegative decimal(18,6), at most 999999999999.999999. Excess scale or range is rejected, not silently rounded. Explicit zero is a free rate, **not** the fallback for an unavailable rate.
- Dates use `[EffectiveFrom,EffectiveTo)`, null end is unbounded. Adjacent intervals are legal; overlap for the same tenant/company/target kind/id/rate kind/currency is rejected. Different targets, rate kinds or currencies are distinct tuples, not silently merged/converted.
- Every approval and approved archive updates an owner-local, uniquely keyed tuple concurrency guard before range validation. Guard, rate mutation and full snapshot publication commit/rollback together in the shared Serializable store transaction. Concurrent first guard creation is protected by the unique tuple key; existing guard uses its application concurrency token. Host must translate/retry concurrency/serialization collisions instead of pretending both approvals succeeded.
- Approved fields cannot be patched: amount, target, currency and dates are immutable. Archive only changes status/activity and advances source version; clone creates a separately mutable draft.
- Currency consumer upserts complete snapshots monotonically; stale/equal events cannot resurrect tombstones or change identity scope. Later currency deactivation does not emit a fictitious changed rate definition. Downstream estimators must consume currency activity themselves (or declare unavailable) when current eligibility matters.

No stock movement, GL posting, actual execution cost, finite scheduling, automatic target fallback, implicit company currency, exchange conversion or standard-cost approval is provided. Nominal routing estimates are computed by the consuming costing owner against its own released-routing/rate/currency projections.

## Verification

The existing owner test executable adds cost-rate regression coverage over its disposable SQLite relational connection: currency ordering/tombstones, unresolved draft readiness, exact published approval snapshots, immutable definitions, clone provenance/ETags, half-open boundary selection, overlapping approval guard rollback, independent rate kinds, explicit zero, precision rejection, scoped hydration, authorization, outbox rollback, legacy cost-rate separation, target deactivation, archival and owner bootstrap. Supported-server concurrent approvals/deadlocks and host idempotency/reliable messaging remain production integration gates, not claims of SQLite equivalence.
