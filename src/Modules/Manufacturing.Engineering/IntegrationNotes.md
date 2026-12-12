# Manufacturing.Engineering setup handoff

## Composition and ownership

Call `AddEngineeringSetup()` and `AddEngineeringSetupEntities(modelBuilder)`; marker `EngineeringModule`. Also retain legacy `AddEngineeringEntities` when composing existing tables. Parent supplies authenticated request scope, HTTP idempotency, atomic module store/outbox and reliable named handler registration. No host/shared/other owner source edits, application database writes or migrations were made by Engineering.

Owned setup tables: EngineeringManufacturingMethod, EngineeringManufacturingMethodVersion, EngineeringReference, EngineeringOperation, EngineeringSelectionGuard, EngineeringReceipt, EngineeringChange, EngineeringNotice, **EngineeringChangeAuthority**, **EngineeringChangeExecution**. The last two store authenticated outgoing command authority and actual owner-local execution receipts/results. Change approval stores immutable ApprovedVersion, ApprovedPayloadDigest and CapturedPermissionsJson. References additionally retain EligibilitySnapshotJson for authoring actions against draft owner versions without falsely marking manufacturing definitions released.

Provider-neutral Version tokens protect aggregates. SelectionGuard serializes competing scoped-part default release checks. All projection/execution effects, receipts and emitted target events/acknowledgements remain inside one WriteAsync transaction. Newly inserted references are flushed inside that transaction before saga queries, so relational queries see new evidence.

BOM/routing eligibility and executable releases have independent EligibilitySourceVersion / ReleaseSnapshotSourceVersion clocks. Actual BOM source status **Active**, not just Released, is accepted. Changed facts never overwrite executable release JSON. Release payloads hydrate in either ordering, including after a newer or same-version archive, without resurrecting eligibility. Unknown executable payloads remain ReferenceNotReady/pending rather than invalid allocations or false release errors. Controlled bootstrap/rebuild must replay actual Released facts as well as Changed/tombstone facts and initialize both clocks; retained effect receipts alone cannot rebuild missing projections.

## Concrete handlers: Manufacturing.Engineering consumer

- EngineeringPartHandler — PartChangedV1
- EngineeringRevisionHandler — RevisionReferenceChangedV1
- EngineeringScopeHandler — ScopeReferenceChangedV1
- EngineeringInventoryReferenceHandler — InventoryReferenceChangedV1
- EngineeringManufacturingReferenceHandler — ManufacturingReferenceChangedV1
- EngineeringSupplierReferenceHandler — Purchasing SupplierReferenceChangedV1
- EngineeringSupplierServiceReferenceHandler — Purchasing SupplierServiceReferenceChangedV1
- EngineeringBootstrapReferenceHandler — Finance BootstrapReferenceChangedV1 (active tenant-global Currency/Tenant projections)
- EngineeringBomReleasedHandler / EngineeringBomChangedHandler
- EngineeringRoutingReleasedHandler / EngineeringRoutingChangedHandler
- **EngineeringMethodChangeImplementationHandler — ChangeImplementationRequestedV2**
- **EngineeringChangeConfirmationHandler — ChangeImplementationConfirmedV2** (Engineering/Method owner only)
- **EngineeringBomChangeConfirmationHandler — BomChangeImplementationConfirmedV2**
- **EngineeringRoutingChangeConfirmationHandler — RoutingChangeImplementationConfirmedV2**
- **EngineeringItemChangeConfirmationHandler — ItemChangeImplementationConfirmedV2**

Consumer code queries only Engineering entities/projections. Producer implementations are not referenced. Finance.Common remains the transitional base dependency for legacy entity scaffolds.

## Manufacturing facts and API

ManufacturingMethodReleasedV1 freezes exact method/family/part/revision/site/BOM/routing identities and versions, applicability, full executable and revision snapshots, allocation IDs/fractions and expected/observed reference evidence. OutputUomId / OutputBaseQuantity / OutputToPartBaseFactor are derived from the validated BOM output and frozen. Only canonical current part-base UOM equality is supported, factor exactly 1; mismatches fail IncompatibleOutputUom even if a packing conversion is known. Old missing fields remain zero/empty unknown evidence, never inferred conversion. Output UOM and part source evidence are frozen with the release.

MethodReadinessChangedV1 means **released manufacturing definition evidence**. An Approved parent revision suffices to avoid circular release gating; operational selection additionally requires Released/effective revision. Approved→Released status-only revision advancement refreshes readiness with current RevisionSourceVersion while preserving the original release snapshot. Method obsolescence/catalog changes block future selection without rewriting historical release JSON.

Primary `/api/v1/manufacturing-methods` routes implement families/version CRUD, immutable clone, bulk draft allocation replacement/options, compact paged options/by-ID hydration, detail/readiness and effective date/quantity/site selection with explained exclusions. Version actions: submit/approve/reject/validate/release/retry/obsolete. Scope-specific defaults precede company-wide defaults, equally specific conflicts fail, and explicitly requested alternates never silently substitute another identity. Validation checks released BOM/routing scope/date/quantity and source evidence, fractional yield/scrap, bounded subassembly cycles, stable operation identities, allocation coverage and current catalog/resource references. Subcontract definition release is supported with complete Purchasing evidence: one typed immutable RoutingSubcontractQuoteV1 per actual subcontract operation, exact operation row/stable IDs, supplier/service IDs and versions, explicit positive service quantity per output and UnitService price, frozen supplier/service source pins, current active Approved nondeleted scoped owner projections, exact pinned economics and complete method effective interval. The quote must directly match canonical part-base UOM and evidenced active company base currency with active UOM/Currency projections; no FX, conversion or legacy hourly-rate inference is allowed. New distinct offerings never replace the old frozen price, and later supplier/service inactivation blocks future readiness without rewriting historical JSON. Manufacturing and Subcontract policies both support these definition facts; outside-processing dispatch/receipt/stock/GL execution remains false.

Release returns 202 plus durable operation/correlation/status URL `/api/v1/manufacturing-engineering/operations/{id}`. Metadata/bootstrap are under `/api/v1/manufacturing-engineering`. Mutations require provider-neutral ETags; approved definitions are immutable. Permissions remain manufacturing.engineering.read/write/approve/bootstrap. Freshness is ObservedNotAuthoritative, not global current-state assurance.

## Executable ECO V2 protocol

**The earlier target-only V1 protocol is retained as a historical DTO, not used for new implementation.** HTTP create/update now authors `Commands`, not `Targets`. Each ChangeCommandV2 has stable LineId, exact Owner/Kind/TargetId/ExpectedVersion, a closed EngineeringChangeActionV2 and an explicit Reason. No generic patch JSON or audit/permission authoring fields. Actions initially supported:

| Owner / kind | Actions | Actual owning permission |
|---|---|---|
| Inventory.Items / PartRevision | Release, Obsolete | Inventory.Items.Revision.Release / Obsolete |
| Manufacturing.BillOfMaterials / Bom | Release, Archive | Manufacturing.BillOfMaterials.Release / Archive |
| Manufacturing.Routing / Routing | Release, Archive | manufacturing.routing.release / archive |
| Manufacturing.Engineering / Method | Release, Obsolete | manufacturing.engineering.approve / write |

Unknown combinations fail; clone/distributed arbitrary edits are not claimed. Release requires Approved Method/PartRevision or Draft BOM/Routing, according to actual owner workflow. Obsolete requires Released; Archive requires an eligible non-archived definition. Reasons for destructive actions are required, maximum 500 characters. At submit, approve, implement and retry the actual IRequestScope must authorize **every owning action** in addition to the ECO action permission. Approval freezes commands, reasons, actor/time, permission whitelist and canonical SHA-256 digest. Retries recheck current HTTP authority.

ChangeImplementationRequestedV2 includes Id=ECO ID, current command Version, OperationId, stable CorrelationId, ApprovedChangeVersion, RequestedBy, ApprovedBy/At, ApprovedPayloadDigest, CapturedPermissions, Commands and UTC Deadline. ChangeExecutionProtocolV2 provides canonical Digest/CommandDigest, closed RequiredPermission/RequiredPermissions and envelope validation. Server-captured audit/permission fields are not exposed in write DTOs. EngineeringChangeAuthority stores each published request version's authenticated actor/deadline so local Method execution additionally verifies those facts against its persisted origin, not an invented request scope or fabricated HttpContext.

Publisher ownership remains strict. Engineering publishes Method ChangeImplementationConfirmedV2. BOM/Routing/Items publish their own sealed contract types derived from its immutable payload base with distinct owning EventNames. Their Contracts depend only on Engineering.Contracts/protocol and messenger Contracts, never implementations; Engineering.Contracts has no reverse owner references. Concrete coordinator adapters pin the expected publisher owner rather than trusting a claimed Owner on another publisher's topic.

The Method handler performs **real shared domain Release/Obsolete cores**. Release starts the same durable local method saga as HTTP, may return WaitingForReferences, and emits success only after the actual method transitions Released with its MethodReleased event. Obsolete performs actual state/selection change and publishes MethodObsoleted. No fake target version bump, receipt-only success, or approval→implementation shortcut. The explicit background actor context comes from verified persisted local authority; public HTTP permission entry points cannot be invoked through it.

Execution receipt key is scoped ECO+correlation+LineId with immutable CommandDigest. Fresh EventId retries replay the same successful result without another target mutation. Pending release retries resume their existing owner-local operation. Timeout/failure records persist codes. Retries preserve original actor, UTC deadline, permissions, operation/correlation and approved line/payload identity; an actually expired original delegation requires a fresh approved ECO/correlation, not silent extension. One rejected line does not skip independently approved lines.

Confirmation V2 echoes the exact operation/correlation, approval version/digest, line, owner/kind/target/expected version/action and command digest. AuthorityDigest is mandatory outcome evidence computed by ChangeExecutionProtocolV2.AuthorityDigest: it freezes tenant/company/ECO/operation/correlation, approval version, requester/approver/time, UTC deadline, sorted captured permission whitelist and approved payload digest, excluding retry EventId/Timestamp/Version/CausationId. Pending and terminal replay both reject changed delegation, and the coordinator compares each owning acknowledgement with the original persisted authority. Succeeded requires actual ResultTargetId==TargetId and ResultVersion>ExpectedVersion; pending/rejected/failed/timed-out carry no fabricated result. Engineering's own success additionally checks its actual persisted execution result, preventing an audit/control-operation version increment from masquerading as domain success. The coordinator marks Implemented only when every approved line has actual success. Duplicate/late pending acknowledgements cannot replace a successful line result.

Typed ECO routes include list/detail/create/update, target options/by-ID hydration, submit/approve/reject/validate/implement/retry; `/engineering-change-orders/metadata` documents all eight actions and server-only fields and `/required-permissions` reports needed/missing authority. Notice CRUD/publication requires actually Implemented ECO; distribution is not simulated.

## Verification

```powershell
dotnet run --project src/Modules/Manufacturing.Engineering/Tests/Manufacturing.Engineering.Tests.csproj -v minimal
```

**36 direct-run SQLite relational cases pass.** Coverage includes half-open defaults, unresolved projections, Approved-parent release, revision status-only readiness refresh, frozen canonical output evidence/mismatch rejection, replay/tombstone ordering, ETags/immutability, waiting release completion, manufactured stable operation allocations/resource invalidation, transaction rollback, actual ECO Method.Obsolete and saga-backed Method.Release, semantic retry deduplication, actual target-version conflicts without inferred external success, independent line execution, persisted timeout/explicit retry, per-owner permission enforcement, forged digest/requester rejection, unchanged receipt/target state when actor/deadline/grants/operation/correlation delegation fields are altered in pending or terminal replay, acknowledgement authority tamper rejection, and rejection of fake success based only on a pending operation's version increment. Tests no longer manually inject a V1 positive confirmation to claim implementation. Additional discovery-construction regression proves no HTTP identity access before authorization. Fifteen serialized subcontract cases cover real Method release under Manufacturing/Subcontract policies, frozen price 12.5 × service quantity 2 × output quantity 3 = nominal 75, later offering price 99 without historical rewrite, supplier invalidation, and rejection of absent quotes, wrong/unknown/inactive currency, wrong UOM, incomplete/expired dates, inactive supplier, deleted service, wrong scope, tampered price, operation-version mismatch, missing source pins and empty quote identity.

Scoped build is clean. Test-only SQLite native dependency is pinned 3.53.3. Standard dotnet test earlier encountered a Windows testhost process-monitor AccessDenied; direct runner avoids that testhost privilege, without escalation. These scoped tests do not claim that Engineering reran the parent's host/native messenger or SQL Server/PostgreSQL/MySQL suites after this V2 change.

## Explicit integration gates / incomplete work

- Parent must register new real V2 request/concrete publisher ack handlers, include new owned tables in its controlled schema/migration process, then rerun cross-owner/HTTP/idempotency/provider tests. Engineering does not edit host or apply application migrations.
- Existing legacy ECO scaffolds and target-only V1 pending data are not automatically backfilled/converted into approved executable V2 commands. Controlled migration/reauthoring/approval is required; missing actions cannot be inferred.
- Actual BOM/Routing/Items action implementations are owned by those agents and composed by parent; Engineering never queries or invokes their implementations. Until their handlers/contracts are configured, corresponding lines remain diagnosable waiting/rejected/timed-out, never faked success.
- Deadlines and statuses are durable; due status is exposed on polling and handler execution/explicit retries persist timeout failures. No autonomous hosted timeout/backoff scheduler is added here.
- External notice document distribution, SDK generation, unrestricted ECO edits, distributed clone, full audit-history query and method costing façade remain out of scope. BOM/Costing own explosion/cost preview and receive immutable method inputs.
- Catalog evidence changes remain conservative and may require upstream new definition/revalidation evidence. Bulk allocation replacement covers draft create/update/delete; individual allocation-row routes and normalized dependency-index fanout optimization remain future work.
- Bootstrap emits original historical release Version with a fresh EventId, then current readiness/tombstone. Consumers must keep per-fact projections/effects separate so later readiness cannot suppress immutable older executable release evidence. Rebuild requires new/reset receipts plus snapshots/delta replay.
