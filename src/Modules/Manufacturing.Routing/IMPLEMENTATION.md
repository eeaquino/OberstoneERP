# Routing setup implementation

## Composition

- `RoutingModule` marker owns existing `RoutingHeader`, `RoutingOperation`, `OperationCapabilityRequirement` identities and the new `RoutingReference` projection.
- Call `AddRoutingSetup(IServiceCollection)` and `AddRoutingSetupEntities(ModelBuilder)`. Existing `AddRoutingModule`/`AddRoutingEntities` remain compatibility entry points; host setup discovery can use the new entries.
- Register concrete handlers with stable consumer names `RoutingPartHandler`, `RoutingRevisionHandler`, `RoutingScopeHandler`, `RoutingInventoryHandler`, `RoutingManufacturingHandler`, `RoutingSupplierHandler`, `RoutingSupplierServiceHandler`, and `RoutingChangeExecutionHandler`. Parent reliable-handler middleware supplies durable event receipts. Handlers retain tombstones, ignore equal/older source versions, and write only own projections.
- No Finance.Common or Manufacturing.Common implementation references and no cross-owner EF navigations remain. Base audit/concurrency fields come from infrastructure-independent `SetupEntity`. IDs of existing row types remain unchanged. Legacy string `RoutingHeader.Version` is now `RoutingVersion`; numeric `Version` is the strong ETag. Parent must adapt downstream legacy consumers and migrate existing family/stable-operation identities separately; this slice performs no migration or application database updates.

## HTTP

Base route `/api/v1/manufacturing/routings` supports POST draft, GET list/search, GET `options`, GET `hydrate` (bounded `Ids`, preserves inactive requested IDs), GET `metadata`, GET/PUT/DELETE `{Id}`. DELETE archives rather than destroying history.

GET/POST `{Id}/versions` lists versions / clones a new version; POST `{Id}/clone` aliases version creation. All family versions preserve the family code, exact part/revision/site authoring bindings, and stable operation identities. New physical rows have new IDs on clone; `StableOperationId` persists across versions.

Operations: GET/POST `{Id}/operations`, GET/PUT/DELETE `{Id}/operations/{OperationId}`, POST `{Id}/operations/reorder` with the complete ordered `OperationIds` array. Reorder performs temporary negative positions and then final positions in one transaction, avoiding immediate unique-index collisions.

Requirements: GET/POST `{Id}/operations/{OperationId}/requirements`, GET/PUT/DELETE the requirement ID subroute. Unique capability and proficiency in `[0,1]` required.

POST `{Id}/validate`, `release`, `archive`, `timing-preview` (`Quantity`). Write commands and clone require the **header** strong `If-Match` ETag; responses provide the resulting header ETag. Permissions are `manufacturing.routing.read`, `.create`, `.update`, `.release`, `.archive`. Tenant/company come solely from authenticated scope. Parent owns API idempotency middleware.

## Immutable publication

`RoutingVersionReleasedV1`, event name `Erp.Manufacturing.Routing.RoutingVersionReleased.V1`, carries full envelope, family/code/version, exact part/revision/site, effectivity (exclusive end), lot applicability, `SourceEvidence`, and executable `SnapshotJson`. JSON schema version 1:

```text
{
  SchemaVersion: 1,
  Routing: { Id, RoutingFamilyId, Version, Status, Values: HeaderInput, Operations: [...] },
  Operations: [{ Id, StableOperationId, Version, Values: OperationInput,
                 Requirements: [{ Id, Version, CapabilityId, MinimumProficiency, IsMandatory }] }],
  SubcontractQuotes: [RoutingSubcontractQuoteV1],
  SourceEvidence: [{ Owner, Kind, Id, Version, EventId, ObservedAt }],
  OwnerSnapshots: [{ Owner, Kind, SourceId, SourceVersion, Snapshot: complete owner event }]
}
```

Root `Operations` is the same ordered executable array as `Routing.Operations`, available to Engineering allocation validation. Snapshot property names are PascalCase (System.Text.Json default); operation scheduling scalar values are materialized under `Values` rather than dynamically read from another owner's entities. Source owners are `Items`, `Scope`, `Inventory`, `Manufacturing`, `Purchasing`; kinds include `Part`, `Revision`, `Company`, `Site`, `Uom`, `WorkCenter`, `ResourceGroup`, `Resource`, `Capability`, `OperationMaster`, `Supplier`, `SupplierService`.

Every successful draft command, clone, release, and archive atomically publishes `RoutingVersionChangedV1` (`Erp.Manufacturing.Routing.RoutingVersionChanged.V1`). It carries envelope, bindings, status, active/released flags, applicability, immutable nullable `SnapshotJson`, and original source evidence. Archive emits inactive eligibility without rewriting the released snapshot. Released authoring data cannot be edited; clone is required.

## Readiness and explicit limitations

Owner-evidenced scope, active nonarchived manufacturable **identity** (Draft or Active setup status; operational activation is deliberately not required), exact Approved or Released revision matching current part source version/effectivity, production/base UOM, workcenter/site/group membership, direct-resource-or-capability XOR, eligible primary and alternate resource pools, mandatory capability proficiency, numeric timing/crew/scrap/transfer bounds, predecessor no-gap/delay, and overlap compatibility are validated. Unknown/inactive/deleted evidence blocks release. Release contains full owner snapshots for used resources/definitions, never another owner's EF entities.

**Not claimed implemented:**

- Actual subcontract dispatch, purchase order posting, receipt, supplier stock/location movements, currency conversion and inferred UOM conversion are not implemented. Approved exact-version subcontract **definition** quotes are supported (below).
- Contracts do not establish aggregate labor availability. Crew sizes above one are draftable but release blocks `CrewCapacityUnknown`.
- Timing preview is nominal serial elapsed duration only; no finite/calendar/capacity scheduling, scrap-adjusted quantities, or overlap simulation is claimed.
- Referenced operation-master defaults are evidence only; authors explicitly enter materialized operation values. Automatic default inheritance and catalog-reference option pickers are not added; owner catalog APIs provide those options.
- No released-version revalidation publication is implemented: source changes require cloning and releasing a new version. Engineering must retain/use immutable original evidence and block readiness when required owner evidence changes.
- Existing legacy rows require parent migration/backfill for family IDs, approved revision/site, stable operation IDs and audit representation. Unknown legacy definitions do not receive a fake released snapshot.

## Subcontract definition prerequisites

`OperationInput` and existing `RoutingOperation` carry `SupplierServiceId`, positive `RequiredSupplierVersion`/`RequiredServiceVersion`, and positive `ServiceQuantityPerOutputUnits`. Projected Purchasing supplier and service must be active, not deleted and Approved; exact current versions are required. Service must be `SubcontractOperation` and `UnitService`, quote dates must cover the entire routing effective interval, `CurrencyId` must exactly match evidenced company base currency, and `ServiceUomId` must directly equal the output part base UOM. Unknown company currency or missing UOM/quote blocks release. No legacy hourly rate fallback exists.

Released root `SubcontractQuotes` is a list of publisher-owned `RoutingSubcontractQuoteV1`: operation/stable-operation IDs, supplier/service IDs/versions/codes, currency, service UOM, UnitPrice, ServiceQuantityPerOutputUnits, PricingBasis and quote dates. Nominal cost for output Q is exactly `Q * ServiceQuantityPerOutputUnits * UnitPrice`. Timing preview includes explicit service quantities/costs; released previews use the frozen quote, never a later service price. Incomplete draft quote evidence produces incomplete/null total cost rather than inventing a price. Historical snapshots do not change after owner quote revisions.

## Approved ECO V2 actual execution

`RoutingChangeExecutionHandler` consumes the canonical Engineering `ChangeImplementationRequestedV2` protocol and supports closed Routing Release/Archive commands only. It validates trusted approval, canonical payload/command digests, captured owner-action permissions and deadline. HTTP and events call the same release/archive domain cores with explicit `RoutingCommandAuthority`. HTTP authority derives from actual authenticated `IRequestScope`; background authority reconstructs only from the verified, transactionally persisted approved receipt. No fabricated `IRequestScope`, HttpContext or id-only V1 request is used.

`RoutingChangeReceipt` has a unique tenant/company/change/approved-version/line identity, command, payload and canonical authority digests, original approved request JSON and result. Shared `ChangeExecutionProtocolV2.AuthorityDigest` pins tenant/company/ECO, approved version, coordinator operation/correlation, requester/approver/approval time, original deadline, sorted exact captured permissions and payload digest. Only fresh EventId/Timestamp/Version/Causation are excluded from retry authority. Changed authority rejects pending execution and terminal replay without overwriting original approval/result. Under the host owner-store transaction, actual target mutation + normal Routing events + durable line result + acknowledgement commit together. Unknown references produce WaitingForReferences without advancing the target; stale versions, changed approved line content and invalid transitions do not acknowledge success. Terminal replay publishes the saved acknowledgement for the original pinned coordinator operation/correlation without repeating the target action. Waiting lines can retry against subsequently observed owner evidence. Host serializable transaction/optimistic concurrency and unique receipt index enforce race safety.

The concrete acknowledgement is **publisher-owned** `RoutingChangeImplementationConfirmedV2` in Routing.Contracts, derived from the common Engineering acknowledgement payload with event name `Erp.Manufacturing.Routing.ChangeImplementationConfirmed.v2`. Engineering must consume this concrete type. Every outcome includes canonical `AuthorityDigest`; terminal replay retains the original authority and does not transplant historical results into a new operation/correlation. Only Contracts dependencies connect owners. Durable per-event reliability remains parent middleware; V2 durable per-line receipts are independent and necessary across different retry event IDs. V1 id-only execution is intentionally not implemented.

## Verification

`dotnet build src/Modules/Manufacturing.Routing/Manufacturing.Routing.csproj` succeeds. `dotnet run --project src/Modules/Manufacturing.Routing/Tests/Manufacturing.Routing.Tests.csproj` uses only disposable in-memory SQLite and covers draft/operation/requirement CRUD, reorder with unique indexes, scope isolation, required/stale ETags, unknown-reference release rejection, complete executable publication, immutable released rows, stable clone IDs, stale/new tombstones, subcontract approved quote release and economic guard failures, frozen nominal costs, crew blockers, actual V2 release/archive, durable retry replay, stale/digest rejection, WaitingForReferences, pending/terminal actor/approval-time/deadline/operation/correlation/permission mutation rejection with immutable receipt evidence, fresh transport-field retry acceptance, no fabricated scope implementations, and simulated acknowledgement failure rolling back target/receipt/events atomically.

The SQLite test project pins `SQLitePCLRaw.bundle_e_sqlite3` 2.1.13, eliminating the previous transitive NU1903 warning. The relational regression releases Routing from a Draft manufactured identity plus exact Approved revision without fake activation, accepts Released revisions, and preserves inactive/archived/discontinued guards. No PostgreSQL/MariaDB/application database was touched.
