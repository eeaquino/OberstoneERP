# Purchasing supplier and service setup

## Ownership and host composition

Purchasing.Common owns independent company-scoped `SupplySupplier` and `SupplierService` setup. A supply supplier is **not** the Finance.AccountsPayable canonical Vendor. No canonical finance table, operational entity, existing legacy relationship or finance vendor configuration is replaced. Existing Purchasing.Common contained only purchase enums and registration; no setup vendor entity required removal.

Public namespace `OberstoneERP.Modules.Purchasing.Common` exposes marker `PurchasingCommonModule`, `AddPurchasingCommonSetup(IServiceCollection)` and `AddPurchasingCommonSetupEntities(ModelBuilder)`. Apply the setup entity registration after legacy model registration. The parent composition root supplies `IModuleStore<PurchasingCommonModule>` and authenticated claim-derived `IRequestScope`, discovers endpoints in the implementation assembly and registers these concrete handlers with stable consumer name `Purchasing.Common` through its durable atomic effect/receipt wrapper:

- `Setup.PurchasingScopeReferenceHandler`: Finance.Common.Contracts `ScopeReferenceChangedV1` Company snapshots.
- `Setup.PurchasingCurrencyReferenceHandler`: Finance.Common.Contracts `BootstrapReferenceChangedV1` Currency snapshots.
- `Setup.PurchasingUomReferenceHandler`: Inventory.Common.Contracts `InventoryReferenceChangedV1` Uom snapshots.

Only Finance.Common's already-allowed foundation implementation is referenced. Other owners are accessed through publisher contracts and owner-local projections, never cross-owner entity queries or synchronous clients. Contracts target net10.0 and inherit only Anoi.ModuleMessenger.Contracts 1.0.1; event code uses System and messaging contracts only.

## Persistence and scope

Tables: `PurchasingSupplySuppliers`, `PurchasingSupplierServices`, `PurchasingCatalogReferences`, `PurchasingBootstrapReceipts`. The sole business FK is composite tenant/company/supplier ID from service to same-owner supplier, Restrict delete. Company/currency/UOM IDs are local reference identifiers without foreign-owner FKs. Codes are normalized TrimUpper and permanently reserved by a tenant/company unique index, including archived codes. Price mapping is decimal(18,6).

Every business read and command explicitly filters exact tenant and company. Scope and actor IDs come from authenticated claims through IRequestScope, never body/header IDs. CreatedBy/ModifiedBy are user GUIDs. Background snapshots validate their own tenant/company identity without HTTP scope: Company is exact-company; Currency and Uom are tenant-global (`CompanyId=Guid.Empty`). Snapshot identities cannot change tenant/company/kind; stale/same source versions have no stateful effects. Host receipt wrappers provide event-ID deduplication. Read DTOs expose source versions, observation times and actor/audit fields; unknown source metadata remains null rather than inventing readiness.

## API surface

Both `/api/v1/suppliers` and `/api/v1/supplier-services` provide:

- GET collection: Search, Page, PageSize (max 100), IncludeInactive; service dependent filters SupplierId, ServiceType, EffectiveOn.
- GET `/options`: active approved eligible choices; use EffectiveOn for a service quote's requested date. A quote is selected by explicit offering ID, not inferred lowest/newest price.
- GET `/{Id:guid}` with strong version ETag; POST `/hydrate` with at most 100 IDs, including archived historical selections; GET `/metadata`.
- POST collection creates draft (201 + Location + ETag); PUT `/{Id:guid}` updates; POST `/{Id:guid}/approve`; DELETE `/{Id:guid}` archives.
- POST `/reference-bootstrap`: bounded deterministic pages of full snapshots across **all** states, including tombstones. Each event receives a fresh EventId; source Version remains unchanged. Receipt captures actor, correlation, page publication count; no source mutation.

Permissions are `purchasing.suppliers.{read|create|update|approve|archive}` and `purchasing.supplier-services.{read|create|update|approve|archive}`. Bootstrap also requires `setup.bootstrap`. All existing-record commands require a strong quoted positive If-Match version (missing 428, stale 412). Read details and command results return current ETags. Authorization occurs before persistence.

## Offering rules and integration contracts

`SupplierServiceType` is SubcontractOperation=0 or PurchasedService=1. Services have mandatory SupplierId, CurrencyId, ServiceUomId, EffectiveFrom and optional inclusive EffectiveTo. UnitPrice is explicit nominal **UnitService** pricing: nonnegative, less than 10^12, at most six decimal places. JSON UnitPrice is required specifically on service create/update even for zero; supplier writes do not require price. No foreign-currency conversion, hidden default price, aggregation or inferred operational rate is performed.

Unknown currency/UOM/company snapshots may be authored in draft. Supplier must physically belong to the service's current company even in draft. Approval requires an active observed own Company, active approved own Supplier, active observed tenant-global Currency and Uom. Eligibility re-evaluates current local reference states; a parent/reference becoming inactive removes the service from options without rewriting the stored quote. Approving does not synthesize price or operational dispatch. Approved SupplierId/ServiceType/CurrencyId/ServiceUomId/UnitPrice/EffectiveFrom/EffectiveTo are immutable: create a new dated offering for changed economics. Archive retains the original price and scope.

`OberstoneERP.Modules.Purchasing.Common.Contracts` publishes typed full `SupplierReferenceChangedV1` and `SupplierServiceReferenceChangedV1`, EventName `Erp.Purchasing.Common.SupplierReferenceChanged.V1` and `Erp.Purchasing.Common.SupplierServiceReferenceChanged.V1`. Both carry EventId/CorrelationId/CausationId/Timestamp/TenantId/CompanyId/Id/Version/Code/Name/IsActive/IsDeleted/Status (Draft, Approved, Archived). Service adds SupplierId, ServiceType, CurrencyId, ServiceUomId, UnitPrice, EffectiveFrom, EffectiveTo and PricingBasis=UnitService. Future Routing/Costing/dispatch consumers capture exact approved offering ID/version and nominal economics/date/parent references; no operational dispatch exists here. StockPurchasedPart's optional supplier selection remains Items-owner work, not a mandatory initial supplier relationship.

## Verification and limits

Owner-only verification project (no root app dependency): `src/Modules/Purchasing.Common/Verification/Purchasing.Common.Verification.csproj`. Run `dotnet run --project src/Modules/Purchasing.Common/Verification/Purchasing.Common.Verification.csproj --no-restore`. The in-process runner executes xUnit cases against a disposable real SQLite connection, creates physical owner tables, uses a fake owned IModuleStore with actual relational transactions and persisted outbox records. 12 passing cases cover physical model/FK ownership, draft/approval references, scope isolation, ETags/rollback, negative/overflow/explicit-zero price, JSON omission, immutable quote/archive, monotonic tenant-global projections, bootstrap tombstones/audit, permissions, date filtering and inactive-parent eligibility.

Standard dotnet test built successfully but its testhost failed at parent-process OpenProcess with AccessDenied in this delegated environment; the same test methods passed using the in-process executable runner. The parent subsequently pinned the verification project's SQLitePCLRaw bundle to the same patched 2.1.13 version used by the root; a fresh restore/verification is required to certify that final test-project revision.

No frontend, migration, actual application database update, container, purchase order, dispatch, receiving, AP posting, external catalog client, root host wiring or production database run was performed by this owner task. SQL Server/PostgreSQL/MySQL provider-model and root API integration belong to parent verification; owner SQLite success does not claim those runs. Setup tables require a separately reviewed schema rollout before deployment.
