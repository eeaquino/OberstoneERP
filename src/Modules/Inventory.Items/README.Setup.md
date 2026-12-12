# Inventory.Items setup slice

## Composition and boundary

Call `AddInventoryItemsSetup(IServiceCollection)` and `AddInventoryItemsSetupEntities(ModelBuilder)` in host composition. The store marker is `InventoryItemsModule`. Existing Item/Group/Revision/Site/Warehouse/Barcode/Alternative EF configurations remain registered by the existing module registration. No DbContext is injected into endpoints or business services. Business writes and publication use `IModuleStore<InventoryItemsModule>.WriteAsync`, `SaveChangesAsync`, and `PublishAsync` in the same host-owned transaction/outbox.

Items retains the transitional Finance.Common BaseEntity/CostingMethod foundation but no Company/Site navigation. Inventory.Common implementation references, warehouse/bin navigations and cross-owner FKs are removed. PickStrategy/PutawayStrategy come from Inventory.Common.Contracts. Same-owner relationships are retained: a draft requires an existing owned group; warehouse assignments require an existing owned part-site. External catalog/finance/costing references may be unresolved in drafts and return field-path validation diagnostics.

## HTTP surface

Base prefix `/api/v1/inventory` (API authentication and company scope are supplied by the host).

- `/parts`: POST draft, GET bounded search; `/parts/{id}` GET/PUT.
- `/parts/options`, `/parts/hydrate?ids=id1,id2`, `/parts/metadata`, `/parts/references?kind=Uom&ids=...`.
- `/parts/{id}/activate|deactivate|archive|clone|lifecycle` POST explicit commands. Clone accepts a new `code`, clones only owned part-master specification, never costs/GL/BOM/routing or approval evidence.
- `/parts/{id}/validate` POST returns the saved part and current local readiness; `/parts/validate-draft` and `/parts/{id}/validate-draft` POST an unsaved owned-fields draft for validation without persistence/publication; `/parts/{id}/audit` GET.
- `/parts/{id}/manufacturing-evidence` GET is the bounded local projection diagnostic (not a synchronous Engineering lookup).
- `/item-groups` and `/product-families`: POST/GET; `/{id}` GET/PUT; `/options`, `/hydrate`; `/{id}/archive` POST with reason.
- `/item-groups/tree?parentId=...`: bounded adjacency-list children (omitted parentId means roots). `/{id}/descendants` and `/{id}/affected-parts` are bounded subtree previews, capped at 1000 groups/256 traversed levels.
- `/parts/{partId}/revisions`: POST/GET; `/{id}` GET/PUT/DELETE (only drafts may be soft-archived).
- Revision `/options`, `/hydrate`, `/effective?date=2030-01-01`, `/differences?leftId=...&rightId=...`; `/{id}/history`.
- Revision POST `/{id}/submit|approve|reject|return-to-draft|release|obsolete|clone`.
- `/parts/{partId}/sites|warehouses|barcodes|alternatives`: POST/GET; `/{id}` GET/PUT; `/options`, `/hydrate`. PUT `isActive:false` archives/deactivates these policies without deleting historical identity.
- `/parts/reference-bootstrap` POST `{ "kind":"Part", "page":1, "pageSize":100 }`; allowed kinds Part/Group/Family/Revision. Requires `setup.bootstrap`, republishes complete snapshots with fresh EventId and retained source Version. The operator paginates under a coordinated snapshot/delta cutover; no database is modified by merely adding this endpoint.

Lists use Page/PageSize (default 25, maximum 100), stable owner code/reference ordering plus Id, and HasMore. Hydration accepts at most 100 comma-separated IDs and includes inactive values. No EF entity is returned. Part/barcode/policy responses expose validation and observed local reference versions/time/status; `/parts/references` exposes additional readiness facts including observed part/revision versions.

Every read checks `Inventory.Items.Read`. Writes use command-specific permissions listed in `/parts/metadata`; part Create/Edit/Activate/Deactivate/Archive/Clone/Lifecycle, group/family Create/Edit/Archive, policy Assign/Edit, barcode/alternative Create/Edit, revision Create/Edit/Delete and each revision workflow command. Authentication-derived TenantId/CompanyId/UserId are never body fields.

POST master creation/clone returns 201 + Location + ETag. Other writes return saved DTO + ETag. PUT/commands require strong If-Match; child creation requires the parent part ETag; child update/commands require the child ETag and also advance the parent Version in the transaction. Obtain the latest part ETag before creating a subsequent child. Missing/stale If-Match is 428/412, validation is 422 with a field path, invalid transitions are 409, denied permissions 403, out-of-scope identities 404. Host supplies Problem Details and durable API Idempotency-Key handling, not this module.

## Readiness and deliberate limitations

- SetupStatus (Draft/Active/Inactive/Archived) is separate from operational LifecycleStatus. Existing lifecycle defaults do not imply successful setup activation.
- Activation supports Purchased/Stock, Manufactured/Stock, Purchased/NonStock, Purchased/Service and Service/Service. All require active known Company and its authoritative CurrencyId, tenant-global active Currency, compatible known UOM/conversions, active group/family, and exact Finance readiness. Finance evidence must match PartSourceVersion, PartTypeSourceVersion, ItemType/ProductType, CompanySourceVersion and BaseCurrencyId/SourceVersion, including applicable PurchaseExpense/SalesRevenue roles for non-stock/service. Legacy unstamped readiness is unknown, not a certificate. Only Stock requires stocking sites/warehouses, inventory costing, stock quantities and tracking rules. Non-stock/service never needs a fake cost policy, warehouse, manufacturing method, stock quantity or tracking flag; optional sites default IsStocked from the product capability and reject inventory stocking fields.
- Manufactured activation additionally requires enabled manufacturable sites and exactly one applicable released default method at each production site (site-specific precedes company-wide; nondefault/draft alternates cannot overwrite it). The activation probe quantity is positive MinimumOrderQuantity or 1; future execution owners must resolve the actual order quantity. Method readiness must name the latest exact part/revision versions, exact released BOM/routing versions, and the currently observed output-UOM version. OutputUomId must equal current part BaseUomId, OutputBaseQuantity must be positive, and OutputToPartBaseFactor must be explicitly 1; missing legacy output facts never imply a conversion. RevisionControl.None is supported for manufactured stock; optional revisions must have one effective Released default if used.
- Site/warehouse-specific finance/costing events cannot satisfy the company-wide gate. No synchronous cross-owner lookup occurs. Unknown/stale/tombstoned evidence blocks activation.
- Activation advances Version and publishes the new state. The response/readiness remains conservatively pending until finance/costing observe that new version; selectable part options require both Active setup and currently matching readiness. A historic activated status alone is not permission to transact.
- Subcontract/phantom and unlisted activation combinations, revision-required stocked inventory, inferred output-UOM conversions and future lifecycle scheduling remain unavailable. RevisionRequired non-stock/service specifications need an effective Released default but do not claim stock revision capability. Manufacture readiness is not inferred from a boolean alone: separate immutable release/applicability and exact readiness vectors are required. There is no stock/work-order execution or GL posting. Durable setup activation is described below, with explicit retry rather than a fictitious background scheduler.
- Revisions follow Draft → InReview → Approved → Released. Reject/return-to-draft/obsolete are explicit permissioned commands with reason. Released specifications cannot be edited. Purchased revision release requires known company/base-UOM/group facts. Manufactured revision release additionally requires an already released, applicable method with exact Approved parent revision and current part readiness vectors. Approval is published first; BOM/routing/Engineering release independently against that Approved reference; Items only then releases the revision. A later Engineering readiness snapshot can acknowledge the Released status/version without rewriting its frozen release snapshot.
- Effectivity is DateOnly `[from,to)`; overlapping released defaults are rejected while updating the parent concurrency token. Scheduled releases do not update CurrentRevisionId/IsCurrent. Effective queries derive the default from Released, known effectivity, date and interval, rather than the legacy pointer/flag. Legacy DateTime effectivity needs a reviewed owner backfill before these records become selectable; unknown new DateOnly effectivity is not treated as operational.
- Part numbers are reserved identities and cannot be renamed to free/reuse the old number. Released revision and archived identity numbers stay reserved.
- Part API-created drafts permit UOM/tracking edits before activation. Ever-activated, pre-existing legacy identities, or identities with any released method snapshot reject those controlled changes without owner inventory-use/controlled conversion evidence. IsSetupManaged is false by default for legacy rows; creating new APIs cannot silently certify historic stock as unused.
- Runtime costs, valuation methods, legacy GL assignments and balances have no writable DTO fields. Costing/ItemAccounting own these separately.
- Site/warehouse quantity nulls mean inherit; DTOs contain stored and effective values plus source names. Warehouse purchase/sales/manufacturing flags and lead time are sourced from Site, not independently edited. Bin use validates published numeric StorageBinType and warehouse relationship; no operational capacity engine is claimed.
- No migrations, application-database updates, application seed writes, host/shared/catalog/accounting source changes were made by this owner. Verification creates only a disposable in-memory SQLite test schema; it never opens an application connection.

## Durable activation operations

- POST `/parts/{partId}/activation-operations` with the current part If-Match and optional `{operationId,effectiveDate,quantity,siteId}`. Audit/actor/permissions/capabilities are server-captured, never body fields. Structural invalidity remains 422; valid specifications missing downstream facts persist a 202 Pending/WaitingForReferences operation, Location and operation ETag. A completely ready request may complete atomically on this call and still returns its accepted operation resource.
- GET returned Location polls durable status; GET the collection is bounded. POST `Location/retry` requires the operation ETag and `Inventory.Items.Activate`; only the requester or `Inventory.Items.Activation.Manage` manager may retry. A stale target/source conservatively becomes Superseded and retry returns 412 with the persisted operation DTO. POST `Location/cancel` requires operation ETag, `Inventory.Items.Activation.Cancel`, requester/manager and reason; cancellation is audited and terminal.
- Owner-created rows ItemActivationOperation/ItemActivationAttempt persist UUID, correlation, original actor grant, original capability/classification, exact target version/status, source pins, requested UTC date/quantity/site, deadline, attempts and outcomes. Existing master/catalog references use exact captured source versions; absent and readiness snapshots may arrive at the required minimum version, always with exact target/source vectors. Completion persists the actual final observed vector and atomically changes/publishes the part. Company-scoped local reference concurrency tokens and a company selection guard reject concurrent owned invalidation. Tenant-global Currency/Uom/Conversion snapshots are read-only to HTTP business commands: their observed source versions are pinned/revalidated, never re-scoped or mutated to simulate a cross-owner/global lock.
- An optional caller operationId offers stable canonical request replay; conflicting payload/actor/scope cannot replace it. Host Idempotency-Key remains the composition authority. Replay after success accepts the original captured part ETag and returns the same operation rather than repeating activation.
- Effective date is today through 30 UTC days; no early activation occurs for future dates, and the captured date window expires at the following UTC midnight. Explicit retry is required after facts arrive, after restart, or on the scheduled date. **No scheduler is registered and polling/reference delivery does not manufacture completion.** StoredItemsActor deliberately has no ambient permissions; only the private owner core uses the validated stored grant. Current retry/cancel caller permissions are separately checked.

## Typed ECO PartRevision execution

- ItemsEngineeringChangeRequestHandler consumes Engineering.Contracts.ChangeImplementationRequestedV2 only for closed Inventory.Items/PartRevision Release/Obsolete commands. It validates the publisher envelope, canonical approved payload/line digest, exact closed permission whitelist, captured approval/actors/deadline and immutable AuthorityDigest. There is no arbitrary specification patch, fake HttpContext, foreign EF write or fake owner effect.
- ItemRevisionChangeExecution is a durable scope/operation/line receipt; target revision and captured parent versions are pinned. Known structural/stale targets are Rejected, missing downstream release evidence WaitingForReferences, elapsed approval deadlines TimedOut, and actual committed transitions Succeeded. Duplicate/new-event retries replay stored outcomes without repeating target effects; changed approval/delegation or payload cannot replace an existing receipt.
- GET `/revision-change-operations/{id}` polls; POST `/{id}/retry` requires operation ETag, the exact owner action permission and requester or `Inventory.Items.RevisionChange.Manage`. Late references/restarts can be explicitly retried. There is no automatic scheduler. Owner target writes, transition audit and own confirmation publication share the host transaction; failures after mutation propagate to roll back all effects, not commit a rejected receipt around a changed target.
- Publisher-owned Items.Contracts.ItemChangeImplementationConfirmedV2 derives the shared Engineering confirmation base. It reports real result target/version (none while waiting/rejected), owner operation ID, line/command/authority digests and status. Engineering composition must consume this concrete Items event, never pretend request receipt equals implementation. The contracts project references Engineering.Contracts for this protocol only, not any foreign implementation.

## Publisher contracts

Namespace `OberstoneERP.Modules.Inventory.Items.Contracts` (DTO/events only).

All snapshots have EventId, Timestamp, TenantId, CompanyId, Id, Version, IsActive, optional CorrelationId/CausationId.

- `PartChangedV1`: PartNumber, Name, ItemGroupId, ProductFamilyId, ItemType/ProductType/SetupStatus/LifecycleStatus strings, LifecycleEffectiveDate/ChangeReason, Base/Purchase/Sales/Production UOM IDs, RevisionControl/SerialTracking/LotTracking strings. **IsActive denotes non-archived/non-deleted reference identity, including drafts. Operational consumers must also check SetupStatus and their own readiness.**
- `ItemGroupChangedV1`: Code, Name, ParentItemGroupId, IsActive.
- `ProductFamilyChangedV1`: Code, Name, IsActive.
- `RevisionReferenceChangedV1`: PartId, PartVersion, RevisionCode, Status, Specification, DateOnly? EffectiveFrom/To, IsDefault, ApprovedBy/At, ClonedFromRevisionId. Approval/reference evidence is published before release; release does not manufacture BOM/routing/method evidence.

## Concrete consumers

Register each under stable consumer **Inventory.Items**:

| Handler | Publisher contract | Effect |
|---|---|---|
| ItemsScopeReferenceHandler | Finance.Common.Contracts.ScopeReferenceChangedV1 | Company/Site full local snapshot including authoritative Company.CurrencyId |
| ItemsBootstrapReferenceHandler | Finance.Common.Contracts.BootstrapReferenceChangedV1 | Tenant-global Currency/Tenant full local snapshot |
| ItemsInventoryReferenceHandler | Inventory.Common.Contracts.InventoryReferenceChangedV1 | Uom/Conversion/Warehouse/Location/Bin full local snapshot |
| ItemsAccountingReadinessHandler | Finance.ItemAccounting.Contracts.PartAccountingReadinessChangedV1 | Company-wide exact part/type/company/base-currency/date and role certification |
| ItemsCostReadinessHandler | Inventory.Costing.Contracts.CostReadinessChangedV1 | Company-wide policy/applicability/exact-part-version readiness |
| ItemsMethodReadinessHandler | Manufacturing.Engineering.Contracts.MethodReadinessChangedV1 | Latest exact method-version source evidence in own ItemMethodReference |
| ItemsMethodReleasedHandler | Manufacturing.Engineering.Contracts.ManufacturingMethodReleasedV1 | Immutable scalar method-version release/applicability/output facts |
| ItemsMethodRetiredHandler | Manufacturing.Engineering.Contracts.ManufacturingMethodObsoletedV1 | Retained method-version retirement tombstone; delayed release/readiness cannot resurrect it |

| ItemsEngineeringChangeRequestHandler | Manufacturing.Engineering.Contracts.ChangeImplementationRequestedV2 | Actual owned typed PartRevision Release/Obsolete execution and Items-owned confirmation |

Method projections have independent release/readiness/retirement source sequence fields and are keyed by method-version Id, not part Id. Same-version readiness can hydrate alongside the release fact; a different draft or alternate ID cannot replace the existing released default. Reference handlers only project facts locally and do not activate parts or update another owner's rows. The explicit ECO request handler is stateful owner execution, not a projection handler; it can transition only owned revisions after approved protocol validation.

Snapshot handlers use monotonic SourceVersion upserts with scoped immutable identities and retained inactive rows. Stale/equal versions cannot resurrect tombstones. Their only effect is local reference replacement (not stateful business mutation); host transactional receipts/outbox wrapper remains required for composed reliable delivery. Storage Version is a concurrency token. Source conversion `target quantity = base quantity * factor` is projected explicitly as Target→Base reciprocal, never inferred multi-hop; part-specific conversion takes precedence.

## Verification

```
dotnet build src/Modules/Inventory.Items/Inventory.Items.csproj
dotnet run --project src/Modules/Inventory.Items/Verification/Inventory.Items.Verification.csproj
```

Verification runs 40 domain-only cases plus 116 SQLite-backed checks in an owned disposable in-memory schema using real EF mappings/transactions and persistent test outbox rows. It covers all three service/non-stock combinations, durable pending/new-DbContext restart, explicit retry, captured actor/source pins, stable logical operation replay, changed payload, stale ETags/target, cancellation/timeout, actual business/outbox rollback, cross-company identity isolation, typed ECO Release/Obsolete, immutable command and authority receipt binding, duplicate delivery, missing permission, waiting/resumption, and rollback after actual target save. SQLite native test dependency is explicitly pinned to patched SQLitePCLRaw.lib.e_sqlite3 3.53.3. These are **not** claims of production provider behavior, HTTP/OpenAPI integration, host authorization, multi-process concurrency or a stock/GL engine. Parent integration must test those separately.
