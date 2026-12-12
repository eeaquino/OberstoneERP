# Bill of materials setup

Owned projects: Manufacturing.BillOfMaterials and Manufacturing.BillOfMaterials.Contracts. No database updates are performed.

## Integration

- Register `AddBillOfMaterialsSetup(IServiceCollection)` and `AddBillOfMaterialsSetupEntities(ModelBuilder)` in addition to the existing `AddBillOfMaterialsEntities` mappings.
- Store marker: `BillOfMaterialsModule`; the `IModuleStore<BillOfMaterialsModule>` adapter must enforce owned-assembly access, authenticated scope and relational transaction/outbox atomicity.
- Consumer name: `Manufacturing.BillOfMaterials`. Concrete handlers: `BomPartReferenceHandler` (`PartChangedV1`), `BomRevisionReferenceHandler` (`RevisionReferenceChangedV1`), `BomInventoryReferenceHandler` (`InventoryReferenceChangedV1`, Uom/Conversion effects), `BomScopeReferenceHandler` (`ScopeReferenceChangedV1`). Parent's reliable wrapper supplies transactional event receipts. Snapshot projection upserts additionally ignore equal/older source versions and retain tombstones.
- Publisher contracts: `BomVersionReleasedV1` (immutable executable `SnapshotJson`, `SourceVersions`), `BomVersionChangedV1` (draft/version changes and inactive archive/deletion facts). Both expose tenant/company, exact version-row Id, monotonically increasing Version, BomFamilyId, PartId, PartRevisionId, SiteId, VersionLabel and half-open effectivity. Released event correlation is the persisted release-operation ID.
- Engineering owns component-to-routing-operation allocations. Snapshot component `Id` is stable within an immutable version. No cross-owner operation FK or inferred sequence linkage is introduced. Clones rekey child identities; they do not silently copy method allocations.

## Typed ECO execution

`BomChangeExecutionHandler` consumes Engineering publisher `ChangeImplementationRequestedV2` and publishes own `BomChangeImplementationConfirmedV2` (`Erp.Manufacturing.BillOfMaterials.ChangeImplementationConfirmed.v2`), derived from Engineering's common confirmation payload. The concrete DTO lives in BOM.Contracts, referencing Engineering.Contracts without any implementation dependency. The test publication adapter enforces concrete event assembly ownership, matching the root guard. No legacy ID-only V1 command handler exists. Its envelope validation checks exact publisher, tenant/company, actor/approval, typed action permission, canonical full-command digest and stable command identity. Supported commands are `Owner=Manufacturing.BillOfMaterials`, `Kind=Bom`, actions Release and Archive; archive requires the approved reason.

HTTP and event paths share owner ReleaseInTransaction/ArchiveInTransaction cores with an explicit trusted command authority. Events do not fabricate HttpContext or IRequestScope. The exact ExpectedVersion must match the owner target, with its normal provider-neutral optimistic concurrency check. Release performs full existing reference/type/UOM/cycle/effectivity validation and captures the immutable snapshot; Archive performs a real inactive transition and persists its owner operation too. Already-archived targets are rejected rather than artificially bumped.

Own `ManufacturingBomChangeExecutionReceipts` table has unique tenant/company/change/engineering-operation/line identity and stores approved payload, command and authority digests, exact expected version, real target-operation/result versions, errors and Pending/Rejected/Succeeded/TimedOut state. Fresh event retries with unchanged identity replay historical terminal results without repeating owner effects. Changed command/actor/approval/permissions/deadline provenance conflicts do not overwrite original receipts. Missing references preserve a Pending receipt holding the required target version and can retry on a new event after snapshots arrive; deadline expiry produces TimedOut without mutation. An acknowledgement, receipt, owner operation, immutable release/inactive event and business mutation commit together in the module store transaction. Success is emitted only for an actual successful owner operation with real result version greater than ExpectedVersion (and an immutable release snapshot for Release).

Tests additionally verify actual typed release/archive, persisted evidence, fresh-event replay, changed digest/actor conflict, stale target, wrong company, missing permissions, pending-reference retry, timeout, and rollback of business/operation/receipt when confirmation publication fails. This extends local disposable SQLite coverage; production outbox crash/replay and messaging trust/permissions composition remain host integration gates.

## API

Base: `/api/v1/manufacturing/boms`.

- GET base, `/options`, `/hydrate`, `/metadata`, `/{id}`, `/{id}/versions`.
- POST base; PUT/DELETE `/{id}`; POST `/{id}/versions`, `/clone`, `/archive`, `/validate`, `/release`.
- GET `/{id}/components`, `/{id}/components/{componentId}`; POST component collection; PUT/DELETE component detail.
- GET/POST `/{id}/components/{componentId}/alternates`; GET/PUT/DELETE `.../alternates/{alternateId}`.
- Component and alternate collections provide `/options` and `/hydrate` GETs; bounded saved-ID hydration uses `Ids`.
- GET `/references/options`, `/references/hydrate` (`Kind=Part|Revision|Uom|Company|Site`; revisions depend on `PartId`). These are local projection lookups; authoritative live chooser/bootstrap remains each publisher's responsibility.
- GET `/{id}/explosion?quantity=...&date=...`, `/where-used/{partId}`, `/operations/{operationId}`.
- Page/pageSize search uses stable ordering; pages cap at 100, ID hydration at 100. Explosion and cycle traversal cap depth at 32 and lines/visits at 10,000.
- Permissions: `Manufacturing.BillOfMaterials.Read|Create|Update|Delete|Clone|Validate|Release|Archive`.
- Mutations require aggregate strong `If-Match` (except new family creation). Children advance parent Version. Parent middleware supplies durable actor/scope/route/body-bound Idempotency-Key handling for mutating POSTs. Missing/stale ETags return 428/412.
- Drafts can retain unknown projected references. Release blocks missing/inactive/scope-incompatible references, invalid quantities/UOMs/type/effectivity, nonapproved revisions, cycles and ambiguous primary applicability. Approved parent revision is sufficient, avoiding MOM/revision release circular dependency.
- Release returns 202 and a persisted local Succeeded/Rejected operation with issue JSON/status URL. This owner validates immediately; it does not pretend to implement Engineering's distributed release saga or retry waiting references in background.
- Released snapshots capture resolved effective component revisions, component/alternative IDs, canonical UOM IDs, quantities, yield/scrap, type, backflush, fixed quantity, comments/reference designators, exact child BOM references and frozen child UOM factors. Recursive historical explosion reads those snapshots and never changes stock/account balances. Alternatives are explicit choices, not automatic substitution during preview.

## Schema and migration review

Reuse existing BillOfMaterial/BOMComponent/BOMAlternateComponent identities. BillOfMaterial is an exact version row; BomFamilyId is the stable family. Rename the old string Version column to VersionLabel before introducing inherited long Version for concurrency; backfill BomFamilyId consistently per tenant/company/code, canonical Uom IDs and exact part-revision associations through an authorized migration. Legacy Uom/BaseUom strings are compatibility fields, not validation authority. Do not release legacy rows until evidence is complete.

Unique keys become tenant/company/code/version-label and tenant/company/family/version-label, replacing company/code uniqueness. Scope entity navigations/FKs are removed, retaining opaque IDs and owner projections. Component/subassembly/alternate relationships remain same-owner. New tables: ManufacturingBomReferences, ManufacturingBomReleaseOperations, ManufacturingBomChangeExecutionReceipts. Owner operations additionally persist Action and approved Reason. SubAssemblyBOMId uses NoAction to preserve pinned references and avoid SQL Server multiple cascade paths; direct component-parent cascade is retained. Provider-specific migration scripts must be generated/reviewed by the host owner, not applied by this module.

## Verification and limitations

Run `dotnet build src/Modules/Manufacturing.BillOfMaterials/Manufacturing.BillOfMaterials.csproj` and `dotnet run --project src/Modules/Manufacturing.BillOfMaterials/Tests/Manufacturing.BillOfMaterials.Tests.csproj`.

The test executable creates only disposable in-memory SQLite, using SQLitePCLRaw.bundle_e_sqlite3 3.0.2. Assertions cover normalized draft identity, ETags, child aggregate version, approved-parent release, durable operation, source evidence, scrap explosion, immutable versions, clone identities, cycles, pinned recursive subassembly/UOM behavior after catalog deactivation, archival snapshot preservation, stale tombstone delivery and relational business rollback. Its publication adapter stages events in memory; it does not substitute for host real-outbox/dedup/HTTP-idempotency integration tests.

SQL Server/PostgreSQL/MySQL provider matrices, concurrent primary-applicability releases, projection bootstrap/rebuild cutover, host authorization/HTTP/OpenAPI SDK examples, cross-owner saga behavior and real outbox crash/replay tests remain integration gates. Common/catalog agents must publish existing-master bootstrap snapshots; this module never queries their implementation tables. No work-order execution, inventory movement, GL posting, cost estimates, unrestricted multi-hop conversion, automatic alternative substitution or UI is claimed. Where-used supports bounded recursive owner-BOM/alternative usage closure (`Recursive=false` for direct usages).
