# Part / Product / Revision setup — implementation plan

**Status:** Implemented and verified for the documented fresh-model/API scope. Final full-host suites pass **358/358 in Debug and 358/358 in Release**, with no skips and zero build warnings/errors; supported physical-provider schema/storage and explicitly synthetic upgrade rehearsals execute. Client setup/lookups/hydration, independent owner contracts, real HTTP business journeys, controlled rebuild/recovery and native durable delivery are implemented. See [verification](<Setup-Verification.md>) for exact boundaries. No application database update or automatic seed has been performed. Authentic historical-schema review and production deployment authorization remain separate gates; this is not an authorization to apply migrations.

## 1. Outcome and scope

Deliver a complete, documented API that lets a client configure a purchasable, sellable, stocked, or manufactured part, its revisions, site/warehouse policies, accounting defaults, and versioned method of manufacturing. No frontend is built, but every feature includes the reads, selection options, validation, permissions, status, and concurrency information a frontend needs.

Use **Part** as the public business term and the existing **Item** identity internally. Product is a classification of the same master, not a second duplicate product entity. A part revision is not a new SKU; a manufacturing method, BOM version, and routing version are separate identities pinned to that part revision.

Initial delivery includes master/setup maintenance, reusable setup catalogs, release/readiness validation, simulated account determination, BOM explosion, and manufacturing cost estimates. It does **not** implement stock movements, purchasing/sales documents, work-order execution, actual GL posting, full MRP/scheduling, or an unrestricted configurator. Define stable integration contracts for those later implementations. Preview/estimate endpoints never change stock, costs, or account balances.

Follow [developer instructions](../AI_Instructions.md) and [ModuleMessenger conventions](Module-Messaging.md).

## 2. Existing foundation and gaps

| Inspected foundation | Reuse and required change |
|---|---|
| [Item](../src/Modules/Inventory.Items/Entities/Item.cs) | Already has types, UOM IDs, tracking, costing fields, lifecycle, and five account IDs. Add draft/setup readiness distinct from operational lifecycle; separate finance/costing ownership rather than expanding this into an all-module entity. |
| [ItemRevision](../src/Modules/Inventory.Items/Entities/ItemRevision.cs) | Draft/review/approval/release statuses exist. Add explicit release commands, revision applicability rules, immutable released specifications, and concurrency-safe current-revision handling. |
| [ItemGroup](../src/Modules/Inventory.Items/Entities/ItemGroup.cs) | Hierarchy and four GL defaults exist. Implement group APIs/hierarchy validation and move GL mapping authority into the finance boundary. |
| [ItemSite](../src/Modules/Inventory.Items/Entities/ItemSite.cs), [ItemWarehouse](../src/Modules/Inventory.Items/Entities/ItemWarehouse.cs) | Stocking/replenishment/bin configuration exists. Add APIs, consistent override semantics, scope validation, and local catalog projections. |
| [Inventory item EF mappings](../src/Modules/Inventory.Items/EntityConfigurations/InventoryItemsConfigurations.cs) | Unique codes/assignments exist, but direct warehouse/bin relationships cross module boundaries. Replace these relationships in this slice with scalar IDs and owner-published reference projections; retain same-module relationships. |
| [Account](../src/Modules/Finance.ChartOfAccounts/Entities/Account.cs) | Posting, active, control-account, currency, and dimension flags support account choices. Implement authoritative lookups and finance-local eligibility rules. |
| [BOM](../src/Modules/Manufacturing.BillOfMaterials/Entities/BillOfMaterial.cs), [components](../src/Modules/Manufacturing.BillOfMaterials/Entities/BOMComponent.cs) | BOM versions/effectivity, yield/scrap, alternatives, and operation-sequence links exist. Missing explicit part-revision/version binding; string UOMs need canonical IDs and conversion validation. |
| [Routing](../src/Modules/Manufacturing.Routing/Entities/RoutingHeader.cs), [operations](../src/Modules/Manufacturing.Routing/Entities/RoutingOperation.cs) | Version/effectivity, lot ranges, resources/capabilities, timing, overlap and subcontract flags exist. Need a manufacturing-method aggregate and durable links to the exact BOM/routing versions. |
| [Engineering](../src/Modules/Manufacturing.Engineering/Entities/EngineeringEntities.cs) | ECO/notice scaffolding exists. Extend this module to own manufacturing methods and their release coordination; do not implement a second BOM or routing here. |
| [UOM](../src/Modules/Inventory.Common/Entities/UnitOfMeasure.cs), [conversion](../src/Modules/Inventory.Common/Entities/UnitOfMeasureConversion.cs) | Support reusable catalogs and item-specific conversions. Define scope, conversion direction, precision, and deterministic conversion selection. |
| [Inventory balance](../src/Modules/Inventory.Common/Entities/InventoryBalance.cs) | Has item/warehouse/lot/serial granularity but no revision ID. Revision-required stock cannot be promised until balance and movement models support revision granularity. |
| [Host](../OberstoneERP/Program.cs) | Registers services/messaging but currently has no application build/run pipeline. Finish host bootstrap, authorization, FastEndpoints/OpenAPI, and resolve EF model blockers before delivery. |

At the original pre-implementation review, no FastEndpoints endpoint implementations were found under the module source tree. Owner setup endpoints now exist; their presence alone is not proof that business workflows work. See the [client guide](Setup-Client-Guide.md), executable HTTP journeys and provider verification results.

## 3. Module independence: non-negotiable design

1. Each module owns its tables, domain behavior, write APIs, events, and read projections. The shared physical DbContext is infrastructure convenience, **not** permission to query or update another module's entities.
2. Cross-module references are opaque IDs with local projected identity/eligibility data. No cross-module entity navigation, new cross-module database FK, synchronous module service call, repository sharing, or controller-to-controller call in this implementation slice.
3. Publisher-owned Contracts projects expose immutable versioned DTOs/events only, referencing `Anoi.ModuleMessenger.Contracts` 1.0.1. Consumers reference these contracts, never producer implementations. Host/infrastructure composes adapters; module business code does not depend on the host project.
4. Every cross-module state change travels through ModuleMessenger: business write + outbox in one transaction, named consumer per module, transactional dedup per handler/effect, monotonic source versions, and tombstones for deactivation/deletion. Unrelated modules do not need handlers until they implement a real effect.
5. A consuming module validates against **its own** reference projections. Unknown, inactive, incompatible, or insufficiently current references cannot be silently accepted as ready. Drafts may retain unresolved references and expose errors; activation/release is blocked until required evidence is available.
6. The frontend calls an owning module's public HTTP APIs directly for live selection lists. This is external client access, not an inter-module call. For example, a part form reads GL options from ChartOfAccounts and saves mappings to ItemAccounting. Inventory.Items never queries ChartOfAccounts to populate the form.
7. There is no global atomic save across tabs/modules and no two-phase commit. Local saves return immediately; distributed validation/release is an asynchronous operation with a durable correlation ID, progress, failures, timeout, and retry policy.
8. Shared foundation types are allowed as a transitional dependency, but shared mutable Company/Site/tenant data needs published contracts and local references. Inventory.Items currently depends on Inventory.Common implementations; remove that dependency in this slice. Document remaining legacy dependencies elsewhere rather than claiming all 77 modules are independent already.

### Ownership map

| Module | Authority in this release |
|---|---|
| Inventory.Items | Part identity, product classification, item groups/families, revisions, barcodes/substitutes, selected UOM IDs, item-site/item-warehouse setup. |
| Inventory.Common | UOM/conversion catalog, warehouse/location/bin reference catalog, inventory-use facts needed to guard destructive setup changes. Resolve overlapping warehouse catalogs before publishing contracts. |
| Inventory.Costing | Valuation/costing policy, standard cost versions, estimates and later valuation. Runtime cost is not editable part-master data. |
| Finance.ChartOfAccounts | Account identity/status/postability, account types/groups, account-role eligibility rules and required dimensions. |
| **Finance.ItemAccounting — new module** | Posting roles, posting groups, company defaults, part/group/site mapping assignments, deterministic effective account resolution, readiness and mapping history. Uses local part/account projections. |
| Manufacturing.Common | Work centers, operation masters, resources/groups/capabilities/calendars and setup options. |
| Manufacturing.BillOfMaterials | BOM headers/versions/components/alternatives, release snapshots, explosion and BOM validation. |
| Manufacturing.Routing | Routing headers/versions/operations/requirements and routing release snapshots. |
| Manufacturing.Engineering | Method of manufacturing versions, explicit BOM/routing bindings, coordinated release, ECO link and method selection rules. |
| Finance.Common / platform owner | Authorized tenant/company/site catalogs. Establish a single owner and publish scope data; do not seed competing catalogs. |

Finance.ItemAccounting owns GL assignments even when edited on a part, group, or warehouse screen. Migrate existing Item/ItemGroup GL fields and the [warehouse inventory override](../src/Modules/Inventory.Common/Entities/Warehouse.cs#L29-L30) there with a compatibility window and backfill audit. Existing part cost fields become read-only projections/compatibility outputs; Inventory.Costing owns changes. Avoid two authoritative writers throughout migration.

## 4. Functional model

### 4.1 Part master and supporting catalogs

- Identity: company-unique normalized part number, name/descriptions, searchable aliases, group, optional product family, product type, supply type, operational flags, dimensional/trade metadata. Reserve numbers safely; do not promise a unique number solely from a preview.
- Support existing purchased/manufactured/subcontract/phantom/service/expense/asset/packaging/consignment classifications. Publish an allowed-combination matrix instead of letting clients combine incompatible type/stock/tracking flags.
- Base/purchase/sales/production UOMs; explicit conversions, precision, quantity rounding, purchasing minimums/multiples and lead times. Item-specific conversions override global conversions; reject ambiguous paths and invalid dimensional conversions. Pack-size conversions require explicit part data.
- Catalog maintenance: hierarchical item groups, optional product families, reusable posting groups, UOMs/conversions, sites, warehouses/bins, operation masters/resources. Clients can create these through the correct owner APIs without a direct SQL prerequisite.
- Ancillary setup: barcode uniqueness, alternate/substitute parts, conversion ratio/effectivity, default purchase/sales descriptions. Detailed vendor/customer pricing and document-storage integrations are later slices, with reserved contract links rather than fake functionality.
- Create as `Draft`; independently store readiness and lifecycle (`Active`, `Runout`, `PhaseOut`, `Discontinued`, `OnHold`). Explicit activate/deactivate commands, allowed transitions, effective dates, reason, audit. A part is not operational merely because the legacy lifecycle default is Active.
- Archive rather than delete any released/referenced setup. Prevent group cycles, reparenting that invalidates effective mappings, cross-company associations, and number reuse that would corrupt historical identity.

### 4.2 Revisions

- Revision code unique per part, specification/description, effectivity, release audit and ECO references. Use DateOnly for business effectivity and UTC DateTimeOffset for audit/events; site timezone defines business-date selection.
- Draft → InReview → Approved → Released; explicit reject/return-to-draft/obsolete commands with permissions and reasons. Workflow-engine integration is event-based, not required to edit an initial draft.
- Released revisions are immutable; changes produce a new draft by cloning selected specifications, with provenance. Cloning BOM/routing across owners is separate correlated work, not one cross-module transaction.
- Define `[effectiveFrom, effectiveTo)` intervals. Reject overlapping *default* revision/method applicability; permit historical revisions and explicitly selected alternates under policy. Scheduled releases do not prematurely change the effective current revision.
- `CurrentRevisionId` and `IsCurrent` must not become competing authorities. Prefer time/site-aware effective-revision queries and derive display flags; use a single concurrency-safe default pointer only where business policy requires it.
- Future transactions pin part revision and method/BOM/routing versions. Reject silent substitution of a newer revision into open or posted documents.

### 4.3 Inventory and costing setup

- Company part defaults → site → warehouse overrides for stocking, reorder/safety/min/max quantities, lead times, ABC/cycle count, pick/putaway strategy, receiving/shipping/default/fixed bins. Return stored overrides **and** effective values with source information.
- Site/warehouse enablement includes allowed purchasing/manufacturing/sales, negative-stock policy, serial/lot capture timing, revision tracking, shelf life/expiry and inventory-status eligibility.
- Validate warehouse belongs to site/company and bin belongs to warehouse; bin permissions/capacity/type must match intended use. Disabled catalog entries remain visible for historical hydration but are not selectable.
- Validate nonnegative quantities, min ≤ reorder ≤ max where configured, positive multiples, positive shelf life, compatible UOMs, integral serial quantities, and stock/service type restrictions.
- Costing API manages applicable FIFO/average/standard/etc. policies supported by the existing model, cost currency, effective date, material/labor/overhead/subcontract buckets, and draft/approved cost versions. Never let a generic part PATCH alter running unit cost or balances.
- Base UOM, tracking mode, valuation method, and revision granularity changes require inventory-use evidence and a controlled conversion/migration procedure if stock or open transactions exist. Unknown evidence means pending/rejected, not assumed safe. Inventory owners enforce their own transaction guards as well.
- Resolve duplicate warehouse-model ownership first. Add revision IDs to the necessary inventory movement/balance contracts before enabling revision-required stocking; no claim of operational revision inventory until tested.

### 4.4 Method of manufacturing (MOM)

Manufacturing.Engineering owns `ManufacturingMethod` and immutable `ManufacturingMethodVersion`: part ID, part-revision ID, site applicability, code/name, primary/alternate flag, quantity range, effectivity, supply/production policy, exact BOM-version ID, exact routing-version ID, release state, ECO, and validation evidence.

- First introduce stable BOM/routing family identities plus unique version identities. Existing [BOM uniqueness](../src/Modules/Manufacturing.BillOfMaterials/EntityConfigurations/BOMConfigurations.cs#L16-L21) and [routing uniqueness](../src/Modules/Manufacturing.Routing/EntityConfigurations/RoutingConfigurations.cs#L16-L20) are company + code, so merely inserting another row with a new Version will fail. Migrate to family + version uniqueness; method references point to immutable version IDs, never match free-text Version labels.
- BOM: output/base quantity and UOM, component quantities/UOMs, specific component revision or explicit effective-revision policy, scrap/yield, fixed/variable quantity, phantom/subassembly expansion, substitutes/alternates with priorities, by/co-products, backflush and operation attachment.
- Routing: operation-master defaults with explicit copied-versus-overridden values, ordered operations, work center, resource **or** capability, alternate resource groups, setup/run/queue/wait/move times, time basis, crew, overlap/transfer quantities, no-gap/max-delay rules, subcontract flag/vendor-service references and instructions.
- Components attach to a stable routing-operation identity scoped to the selected routing version; display sequence is not the durable link. Put component→operation allocations in the **method version**, so one BOM reused across alternate routings can have different allocations. Reordering an operation must not redirect consumption silently.
- Subcontract setup requires supplier/service references from Purchasing projections, purchase UOM and cost basis, supplied-material policy, transport/lead time and inspection requirements; a boolean alone is insufficient. Dispatch/receipt execution remains a later slice.
- ECO change lines gain typed target IDs/versions for part revision, method, BOM and routing; approval is not implementation. Expose change-target options and mark Implemented only after correlated owner confirmations.
- Manufacturing methods bind independently released immutable BOM/routing versions. MOM release verifies part revision applicability, component scope/lifecycle/revision, conversion availability, valid resources, no BOM cycles, operation-link coverage, compatible dates/quantity ranges, positive outputs, bounded scrap/yield, and unambiguous default selection.
- Support explicit alternate methods; resolve by part/revision/site/business date/order quantity. Site-specific precedes company-wide; ambiguity is an error, not whichever row was last saved. Explain the chosen method and excluded candidates.
- Purchased/service parts do not require MOM. Phantom assemblies may omit physical routing under explicit policy. Manufactured/subcontract variants declare the exact mandatory sections through metadata.
- Offer multi-level explosion/where-used and material/labor/overhead/subcontract cost preview with input date/quantity, source versions and unavailable-rate warnings. Cap recursion/page sizes; cyclic or unresolved structures fail clearly. Estimates do not publish approved standard costs automatically.
- Avoid a release dependency cycle: approve the part revision first, publish its versioned approval/reference evidence, release its BOM/routing against that **Approved** parent revision, then release the method against that **Approved** revision; Items releases the revision after method evidence arrives. The method is not operationally selectable until the part revision is Released/effective. Purchased revisions can skip the manufacturing gates. Null revision binding is permitted only when the explicit part revision policy allows it.
- Release uses durable event-driven coordination, not a database transaction spanning Engineering/BOM/Routing/Items. Individual modules acknowledge the exact validated versions. Changes invalidate prior evidence; timeout/failed dependencies remain visible and retryable. A released method is an approved historical snapshot, not a guarantee that every referenced master will remain active forever.

## 5. Accounting links, inheritance, and account selection

### Roles, not one GL account per part

Model reusable posting-role mappings. Initial catalog covers InventoryAsset, CostOfGoodsSold, SalesRevenue, PurchaseAccrual/GRNI, PurchaseExpense (non-stock/service), InventoryAdjustmentGain/Loss, ScrapExpense, WIP, Material/Labor/OverheadAbsorption, SubcontractExpense/Accrual, PurchasePriceVariance, ManufacturingVariance, and RevaluationOffset. Define which roles are required by part type, costing policy, and enabled transaction family. Finance determines role/type/control-account eligibility; do not reject all control accounts or assume an account type alone proves suitability.

Roles define candidate accounts; later transaction posting rules select debit/credit roles, currencies, dimensions and balancing for each transaction. Setup does not create journals. Procurement tax/AP control and customer AR control remain their owning modules' responsibilities.

### Deterministic inheritance

Resolve **each role** independently for tenant/company/site/warehouse/business date:

0. For InventoryAsset only: explicit warehouse inventory mapping, preserving the existing warehouse-over-item intent. Other roles do not inherit this account merely because a warehouse is selected.
1. Part + site override.
2. Part company-wide override.
3. Explicit posting group assigned to part (site-specific, then company-wide).
4. Direct item-group mapping, then nearest ancestor group (site-specific, then company-wide at each level).
5. Product-family mapping.
6. Company default.

Each mapping is an effective-dated assignment to a finance-owned posting profile (a versioned role→account/dimension policy), with optional per-role overrides. Product classification hierarchy is not the same as an account group in the chart of accounts. Rule priority is fixed and documented initially; arbitrary overlapping multi-attribute rule engines are out of scope.

Use explicit `Inherit`, `Override(accountId)`, and `NotApplicable` modes, not overloaded nulls. NotApplicable is only valid for roles the current policy does not require. An invalid/inactive explicit mapping blocks readiness; do **not** silently fall through to a different account. Multiple equally specific effective candidates are configuration conflicts.

Preserve transaction-specific policy before generic inheritance: a cost-adjustment offset uses an authorized explicit transaction override, then its adjustment-type mapping, as defined by [CostAdjustment](../src/Modules/Inventory.Costing/Entities/CostAdjustment.cs#L42-L43) and [CostAdjustmentType](../src/Modules/Inventory.Costing/Entities/CostAdjustmentType.cs#L26-L38). Do not silently replace that with the generic part adjustment role. Transfer previews resolve source and destination warehouses separately. Define InventoryInTransit and landed-cost/clearing roles where enabled; accounts for adjustment-type setup use the same finance-owned chooser and mapping boundary.

Mapping preview accepts unsaved draft overrides plus transaction kind, quantity/value, site/warehouse, date and adjustment-type context, and returns account ID/code/name, role, source type/ID/name, profile/version, inheritance chain, date/site, dimension requirements, missing/ineligible reasons, and projection freshness. Provide illustrative balanced debit/credit lines for receipt (inventory/accrual), shipment (COGS/inventory), production issue (WIP/inventory), completion (inventory/WIP), and adjustment direction; keep shipment and invoice revenue events distinct. Group/profile edits include an affected-parts preview and publish invalidation events. Keep posting-time resolved mapping snapshots so later group changes cannot rewrite historical postings.

### GL chooser requirements

`GET /api/v1/finance/gl-accounts/options?role=InventoryAsset&siteId=…&effectiveDate=…&search=…&cursor=…&pageSize=…`

- Scope from authenticated tenant/authorized company, not an untrusted filter alone.
- Return eligible accounts with code, name, type/group, active/posting/control flags, permitted roles, currency and required dimensions; optional filters for number/name/type/group/currency.
- Paginated type-ahead, stable sort, explicit selection eligibility/reason, maximum page size, and ID/batch hydration for saved values. A previously selected inactive account must be displayable but cannot become a valid new selection.
- Lookup reflects authoritative ChartOfAccounts data. Saving a finance mapping validates the Finance.ItemAccounting account projection and captures observed versions. If the projection has not reached the selected version, return `ReferenceNotReady` or pending validation; never force a synchronous module call.
- Display/reference-read permission may be granted separately from account maintenance and balance visibility. Do not expose balances in chooser DTOs.
- On account deactivation, currency/posting/dimension changes, publish events, invalidate impacted mapping readiness, and expose remediation. Actual future GL posting must authoritatively revalidate finance-owned accounting constraints; a successful historical lookup is not permanent authorization.

## 6. API surface and client contract

All routes below are proposed, not existing. Each owner publishes FastEndpoints/OpenAPI request/response DTOs, permissions, examples, error codes, and events. Use one API version and consistent resource naming.

| Owner / resource | Writes and workflows | Reads needed by client |
|---|---|---|
| Scope owner: `/companies/options`, `/sites/options` | Authorized company/site maintenance through the designated owner | Current authorized scope, site relationships, ID hydration; no duplicate organization masters |
| Items: `/parts` | Create draft, update owned fields, clone, activate, lifecycle change, archive | Search/list/detail, `options`, batch hydration, metadata, allowed actions, audit |
| Items: `/item-groups`, `/product-families` | Create/update/reparent/archive | Tree/search/detail/options, descendants, affected parts |
| Items: `/parts/{id}/revisions` | Create/update/clone/submit/approve/reject/release/obsolete | List/detail/options, effective revision, differences and history |
| Items: `/parts/{id}/sites`, `…/warehouses` | Assign/update/deactivate owned policies | Stored overrides, effective configuration and validation diagnostics |
| Items: `/parts/{id}/barcodes`, `…/alternatives` | Maintain/barcode/archive/substitute setup | Search/detail/options, applicability and duplicate diagnostics |
| Inventory.Common: `/uoms`, `/uom-conversions`, `/warehouses`, `/bins` | Owner catalog maintenance | Scoped options, compatible UOMs, conversions, warehouse/site-dependent bins, hydrate IDs |
| Inventory.Costing: `/part-costing-policies`, `/standard-cost-versions` | Draft/update/approve policy/cost versions | Applicable policy/options, effective cost summary, estimates/version history |
| ChartOfAccounts: `/finance/gl-accounts/options`, `/account-types/options`, `/account-groups/options`, dimension catalogs | Account catalog maintenance by finance users | Role/date-aware GL choices, search/filter/hydration, required dimension choices |
| ItemAccounting: `/finance/posting-roles`, `/posting-profiles`, `/posting-groups`, `/accounting-assignments` | Create/update/release profile, assign part/group/family/warehouse/company defaults, archive | Profile/group options, assignment details, effective-role resolution, validation/impact preview |
| Controlling / dimension owners: `/cost-centers`, `/profit-centers`, `/financial-dimensions`, `…/values` | Owner master maintenance/activation | Scoped dimension choices, effective dates, compatible value combinations and saved-ID hydration |
| Purchasing.Vendors: `/suppliers/options`, `/supplier-services` | Maintain purchasing eligibility and outside-processing service arrangements; use the existing authoritative vendor identity, not a new duplicate vendor master | Supplier/service/site/effectivity-filtered choices, price/UOM/lead-time defaults and ID hydration; source owner catalogs/bootstrap must be defined |
| Manufacturing.Common: `/work-centers`, `/operation-masters`, `/resources`, `/resource-groups`, `/capabilities`, `/manufacturing-calendars`, `/shifts` | Catalog create/update/deactivate; resource-group memberships; resource-capability proficiency/priority; calendar/shift/exception maintenance and resource-calendar assignments | Site/resource/group/capability-dependent options, member eligibility, calendar options, default operation values and eligibility |
| BOM: `/boms`, `…/versions`, `…/components`, `…/alternates` | Draft/update/clone/release/archive | Part/revision/site options, detail, explosion, where-used, validation |
| Routing: `/routings`, `…/versions`, `…/operations`, `…/operations/{id}/capability-requirements` | Draft/update/clone/reorder/release/archive; maintain mandatory/preferred capability requirements | Detail/options, default overrides, time estimates, validation |
| Engineering: `/manufacturing-methods`, `…/versions`, `…/versions/{id}/component-operation-allocations` | Bind BOM/routing versions; create/update/delete draft allocations; clone, validate, request release, obsolete | Part/revision/site methods, effective-method resolution, allocation options, release progress and diagnostics |
| Engineering: `/engineering-change-orders`, `…/change-lines`, `/engineering-change-notices` | Draft/update typed targets, submit/approve/reject, request implementation, publish notice | List/detail/options, target ID/version hydration and selection, impact/validation, implementation progress and audit |

**Cross-owner commands:** a part screen submits part changes to Items, inventory costing to Costing, GL mappings to ItemAccounting, BOMs to BOM, routings to Routing and methods to Engineering. It may save tabs separately. No generic Items endpoint silently writes all these modules. Optional setup-summary reads are built from local projections, never request-time fan-out into other modules.

### Required behavior for every feature

- Detail GET and bounded search/list with stable pagination/sorting/filtering. `GET …/options` is a compact selectable DTO, not a dump of EF entities. Provide batch lookup by IDs for reopening forms and explicit inactive hydration.
- Owner metadata: enum codes/labels, required/optional fields, lengths/precision, units, conditional sections, default sources, allowed transitions/actions, feature availability and lookup URLs. Return stable machine-readable rules; server validation remains authoritative. Clients may localize labels.
- Dependent selectors: company→site→warehouse→bin; part→revision→BOM/routing/method; work center→resources/capabilities; posting role→GL→dimensions. Return invalidation hints when a parent selection changes.
- Validation returns field paths and business codes (`DuplicatePartNumber`, `CrossCompanyReference`, `IncompatibleUom`, `AccountNotEligible`, `ReferenceNotReady`, `AmbiguousMethod`, etc.), severity and suggested action. Support dry-run validation without writes, and revalidate on save/release.
- Scoped authorization plus command-specific permissions, field-level control for finance/cost approvals, audit identity from authentication, and no ability to submit arbitrary CreatedBy/ApprovedBy/TenantId.
- Use provider-neutral optimistic concurrency tokens (`ETag`/`If-Match`) for all mutable aggregates; child mutations advance aggregate version. Missing precondition → 428; stale token → 412. Do not assume SQL Server rowversion works unchanged for all providers.
- POST creation → 201 + Location + saved DTO/version; update → 200 with normalized DTO/version; synchronous validation errors → 422; lifecycle/conflicting configuration → 409; forbidden → 403; unauthorized → 401. Unauthorized scope should not leak existence.
- Asynchronous release/activation → 202 + operation ID/status URL. Owner operation GET returns Pending/Validating/WaitingForReferences/Succeeded/Rejected/Failed/TimedOut with per-module evidence, correlation, retriable action and errors. Polling is sufficient initially; future notifications are optional.
- Durable `Idempotency-Key` for create/clone/release commands, scoped by actor/tenant/company/route; same key + different body conflicts. Persist request identity/result transactionally. API idempotency is separate from message deduplication.
- Every result dependent on projections includes `sourceVersion`, `observedAt`, freshness/status and unmet required versions. Show incomplete/pending rather than blank lists or falsely ready status.
- No all-record unbounded dropdowns; errors have correlation IDs and consistent Problem Details, without secrets/stack traces. Provide generated client SDK/OpenAPI examples and a runnable HTTP setup collection.

### Example client journey (no UI implementation)

1. Obtain authorized company/site choices, setup metadata and relevant permissions.
2. Search/create an item group or product family. Read posting-group/profile options and GL choices; save its accounting assignment to ItemAccounting. Wait for required reference projections if the group was just created.
3. Create a draft part, configure UOM/tracking and create revision A. Use returned IDs/ETags for subsequent tabs.
4. Save part-site/warehouse policies using filtered warehouse/bin options; save cost policy to Costing.
5. Read effective GL resolution, choose part overrides if needed, save mapping, and show inherited sources and unresolved roles.
6. For manufacture: create BOM and components, routing/operations, then a method binding their exact versions to revision A/site. Read resource/component/UOM options from their owners.
7. Validate and release BOM/routing/method/revision through their owning APIs; release coordinator verifies required exact versions. Display progress instead of assuming instant cross-module completion.
8. Request part activation; Items requires local readiness evidence for the intended operations. Reopen all tabs using saved-ID hydration. Read warnings, effective method and account-mapping explanation.
9. Group/account changes later update readiness through messaging. Client sees blocked capabilities and remediation without losing historical data.

## 7. Messaging contracts and consistency

Each event has stable EventName, EventId, Timestamp, TenantId, CompanyId where applicable, AggregateId, monotonically increasing AggregateVersion, schema version, correlation/causation, and minimal projected fields. Use separate event IDs for separate facts; retries retain IDs. No EF entities or mutable serialized navigation graphs.

| Publisher | Events (proposed families) | Actual consuming purpose |
|---|---|---|
| Scope/catalog owners | Company/Site/Uom/Conversion/Warehouse/BinReferenceChanged or Retired | Consumers maintain their own scoped validation/chooser reference tables. Tenant-global UOM events explicitly declare scope. |
| Inventory.Items | PartChanged, ItemGroupChanged, ProductFamilyChanged, PartRevisionReferenceChanged/Approved/ApprovalRevoked/Released/Obsoleted, InventorySetupChanged | Finance projects classification; BOM/Routing/Engineering receive exact revision/specification version, approval and scope **before release**; inventory/costing project operating policies. |
| ChartOfAccounts | AccountReferenceChanged/Retired, AccountEligibilityChanged | ItemAccounting projects allowed account metadata and invalidates affected mappings. |
| Finance.ItemAccounting | PartAccountingReadinessChanged, PostingProfileChanged, AccountingAssignmentChanged | Items and future transaction modules project readiness/resolution versions without querying finance tables. |
| Manufacturing.Common | WorkCenter/OperationMaster/Resource/CapabilityReferenceChanged | Routing projects available operational references/defaults. |
| BOM / Routing | BomVersionReleased/Retired, RoutingVersionReleased/Retired | Engineering receives immutable released definitions needed for method validation; costing receives relevant estimation inputs. |
| Engineering | ManufacturingMethodReleased/Obsoleted, MethodReadinessChanged | Items and future WorkOrders/MRP project methods/readiness; costing projects method input versions. |
| Inventory / Costing | PartUsageStateChanged, CostingPolicyChanged, CostReadinessChanged | Items projects usage guards/readiness; finance projects applicable costing policy. |
| Coordinating owner / validators | SetupValidationRequested, SetupValidationCompleted/Rejected | Correlated durable validation saga; addressed validator/evidence version. These are asynchronous message contracts, not built-in request/reply library functionality. |

- Named consumers are module names: Inventory.Items, Inventory.Common, Inventory.Costing, Finance.ItemAccounting, Manufacturing.Engineering, Manufacturing.BillOfMaterials, Manufacturing.Routing, etc. Register only real handlers; individual registration when assemblies contain multiple owners.
- Reference upserts ignore older aggregate versions; gaps trigger reconciliation or block readiness if an event is incremental. Prefer complete minimal reference snapshots so out-of-order updates are recoverable. Preserve tombstone versions so an old event cannot resurrect inactive data.
- Persist handler effect + dedup receipt together; if a handler emits another event, include its outbox in that same transaction. Store saga states/correlation/evidence durably and deduplicate replies; no in-memory-only release state.
- Bootstrap **existing** masters through owner-generated snapshot events or a consistent snapshot/export contract with version boundaries plus delta replay. Specify catch-up cutover and per-record version handling; registering a consumer cannot recreate historical data that was never published.
- New/rebuilt projections must account for changing handler subscriptions: use a controlled rebuild/new consumer strategy and dedup semantics that actually repopulate empty projections. Do not merely reuse a high watermark and call the projection complete.
- Manufacturing.Common additionally publishes versioned resource-group memberships, capability/proficiency assignments and calendar-reference changes; Purchasing publishes supplier/service eligibility for subcontract setup. Engineering publishes typed ECO implementation requests and receives version-targeted owner acknowledgments. Approval revocation invalidates dependent readiness but never rewrites released historical snapshots.
- Owner-local mutations can succeed while another module is offline. ModuleMessenger's default startup catch-up failure can fail the shared host, and poison delivery can affect relay progress. Verify/test isolation behavior; configure an explicit availability/recovery policy rather than promising messaging alone makes every failure independent.
- No real-time global consistency guarantee: readiness describes validated observed versions. Deactivations invalidate downstream setup when received; each operational owner checks authoritative local policy before future effects. Strong cross-owner change locks, if later required, need an explicit reservation/authorization protocol, not assumptions about cache freshness.
- Use retry/backoff/dead-letter administration from the messaging guide; operational UI/API exposes failures, lag, rebuild status, and scoped authorized requeue. Never advance watermarks to hide errors.

## 8. Delivery sequence and gates

| Phase | Work and deliverables | Exit gate |
|---|---|---|
| 0 — runnable foundation | Finish bootstrap/auth/OpenAPI; fix known and discovered EF mapping problems; address existing package vulnerability; provider-neutral concurrency; atomic persistence/outbox adapter; contract-project conventions; module-boundary tests; safe migration scripts. | API boots; real DB outbox rollback/idempotency tests pass; no DB applied without authorization. |
| 1 — catalogs + client contract | Establish scope/UOM/warehouse owners; GL/type/group/dimension chooser APIs; item group/family CRUD; Manufacturing.Common catalog/options; metadata, lookup envelope, ID hydration and HTTP collection. | Client can populate every initial selector without SQL or implementation access; wrong-scope/inactive options tested. |
| 2 — part + revision + inventory | Draft part CRUD/clone/ancillary records, revision state machine, UOM conversions, site/warehouse policies; remove involved cross-module nav/FKs; reference events/projections and existing-data bootstrap. | Purchased/stock/service setup works through API; invalid combinations fail; conflicts/replay/usage guards tested. |
| 3 — finance and costing | Introduce Finance.ItemAccounting/contracts; posting roles/profiles/groups/defaults/assignments; migrate legacy GL authority; precedence resolver/impact preview; Costing policy/version APIs and readiness events. | Client can configure GL for group and part, inspect inherited results and choose compatible accounts; no direct finance-table reads by Items. |
| 4 — manufacturing definition | BOM/routing CRUD/versioning/release, canonical UOM IDs, component revision policies, operation identity bindings, method aggregate, selector/validation/explosion/estimate APIs. | Full manufactured part can be defined; cycles/invalid operation links/ambiguous effectivity rejected; no actual stock/GL effects. |
| 5 — coordinated readiness/release | Durable validation saga, activation requirements by capability, method/revision readiness projections, correlation/polling/retry and invalidation/remediation. | Complete client journey handles pending/offline/rejected cases; released definitions remain immutable and historically traceable. |
| 6 — hardening + handoff | SQL Server/PostgreSQL/MySQL provider tests, authorization/concurrency/performance, dead-letter/rebuild drills, migration/backfill review, OpenAPI/client SDK/HTTP scenarios and operations runbook. | Acceptance suite passes for supported production providers; deployment reviewed and explicitly authorized. |

Implement small vertical slices with their selectors and tests, not all write endpoints first. Recommended first slice after Phase 0: create group → create purchased stock part → choose UOM/site/warehouse → choose GL through owner options → inherited account preview → validate/activate. Then extend to revision-controlled manufactured products.

## 9. Acceptance scenarios

1. A new authorized company user can configure every prerequisite and a stocked purchased part using only documented API requests.
2. A group has inventory/COGS/revenue/accrual mappings; a part inherits them, overrides one role, then removes the override to inherit again. Preview explains exact sources. Group hierarchy and site specificity resolve deterministically.
3. An active non-posting or wrong-company account cannot be selected/saved; archived selected accounts hydrate for display. Missing finance projection produces a meaningful pending/error response.
4. Manufactured revision A links to specific released BOM/routing/method versions; a later revision B cannot modify A or change an existing method snapshot. Scheduled defaults resolve correctly for dates/sites/quantities.
5. Client uses dependent selectors, pagination, search and saved-ID hydration for every setup screen; validation errors map to fields and include next actions.
6. Wrong tenant/company, unauthorized approval/finance edits, stale ETag, duplicate create retries, group/BOM cycles, incompatible UOM and illegal tracking changes are rejected predictably.
7. Outbox and business rollback together; duplicate/out-of-order/replayed messages do not duplicate effects or resurrect old references; a projection rebuild recovers pre-existing masters as well as later changes.
8. Offline consumers do not corrupt other owners; pending release survives restart; failure/timeout/dead letters are diagnosable and recoverable without skipping history. Shared-host startup/relay limitations are explicitly tested.
9. Changing a required GL account or resource invalidates affected readiness and supplies a remediation list; historical definitions and posting-resolution snapshots remain unchanged.
10. No part setup endpoint writes another owner's table, references another implementation project, or calls another module synchronously. Architecture tests enforce this for the implemented slice.
11. Tests cover actual supported provider concurrency/transactions/migrations, not just EF InMemory. Revision-required inventory is not enabled before revision-aware balance/movement tests pass.
12. Setup preview/explosion/estimate endpoints never affect stock, financial balances, published standard costs, or production orders.

## 10. Proposed defaults to approve before implementation

- One part/product identity; revision identity separate; parts scoped per company initially (shared global products later by explicit design).
- New Finance.ItemAccounting owns group/part posting mappings; Engineering owns manufacturing-method coordination.
- Fixed per-role precedence listed above; retain inventory-role warehouse overrides and transaction-specific adjustment policies; product family below item-group hierarchy; no unrestricted rule engine initially.
- Released definitions immutable; one unambiguous default per applicability range; alternates explicitly chosen.
- Existing shared database remains, but logical boundaries and projections are enforced for this slice; later refactoring of unrelated modules is not part of the first delivery.
- Client calls authoritative lookup owners; saves may be pending while projections catch up; tab saves are independent, never globally atomic.
- Initial activation requires setup readiness, not completion of future transaction engines. Unsupported operational features are explicit in metadata, not silently accepted.

**Next deployment action:** Review the actual target historical schema, identity/permissions configuration and owning-module backfill/rollback plan, then obtain explicit deployment/database authorization. Integrated Debug/Release verification and recovery/client handoff documentation are complete for the tested fresh-model scope. The host bootstrap, manufactured-revision HTTP flow and scoped messaging operations have executed successfully; real package storage concurrency/recovery tests have also passed on SQL Server, PostgreSQL and MySQL. Deployment remains separately gated and no application database has been updated. See the [client guide](Setup-Client-Guide.md) and [deployment review](Setup-Deployment-Review.md); do not equate schema generation or isolated storage certification with full ERP deployment readiness.
