# Setup deployment and schema review

## Status and authority

This is a deployment review checklist, not an executable migration or authorization to update a database. No application-database migration, backfill, or data update has been applied by this implementation. Disposable provider-test schemas do not establish application-data ownership or certify a production upgrade. Review actual deployed schemas and migration snapshots before generating an approved upgrade.

Use the [client guide](<Setup-Client-Guide.md>), [implementation plan](<Part-Product-Revision-Implementation-Plan.md>), and [messaging rules](<Module-Messaging.md>) together. Production enablement requires the final integrated SQL Server, PostgreSQL and MySQL/MariaDB physical-DDL and transactional test results; successful model generation or module compilation alone is insufficient.

## Projection epoch deployment review

The integrated generation-qualified/replay model passed all six fresh physical-schema/storage cases with SQL Server, PostgreSQL and MySQL in the **343-pass Debug suite**. Fresh disposable schemas do **not** certify an existing-data key upgrade.

A separate test-only synthetic epoch-upgrade rehearsal passed on all three physical providers: 30 populated projection/receipt tables retained source versions, audits and payloads while receiving the fixed Legacy generation, and 13 seeded business/ACK/history/messaging types stayed unchanged. All created databases were guarded disposable names and were deleted. Its basis is explicitly the 267-test current model minus generation keys/infrastructure, **not an authentic historical deployment snapshot**. It does not certify historical Id-only keys, prior aliases/FKs, new canonical source-audit columns or production rollback. Subsequent model changes require rerunning the rehearsal; actual deployed-snapshot review remains mandatory.

Before separately authorized deployment, enumerate each owner projection table and generation-qualified unique index. Backfill proven existing projection rows to the fixed Legacy generation (`00000000-0000-0000-0000-000000000001`), preserving original tenant/company/source identities and business/source versions; review provider-specific PK/index replacement and dependent FK ownership. Do not generation-convert business masters, business command/ACK/idempotency receipts, economics or history. Engineering's new projection receipt table is distinct from its preserved ACK receipt table. Its nullable `ObsoleteEventJson` stores the genuine publisher-owned retirement envelope atomically for future authoritative exports; legacy missing retirement evidence fails `FrozenSourceUnknown` rather than inventing a reason/version/timestamp.

Review the durable tenant pointer, owner gates/claims, generation receipts and sealed authoritative/derived export tables as independent infrastructure additions. Root startup performs no schema creation, migration or backfill. New operation retry must retain original sealed dataset identities even when the valid worker claim advances. Source-only Finance.Common requires a genuine frozen publisher manifest, not a dummy projection subscriber.

Deployment must also establish independent canonical expectations and actual all-owner drain/catch-up before gate release. `OwnerPrepared` never makes one owner's epoch visible. The host now registers the actual v2 bridge and real owner adapters; missing typed capabilities still fail closed. The final Debug and Release suites each pass 358 cases, including genuine twelve-owner HTTP publication/release and native fenced handoff recovery. Separately scoped actual Root bridge/finalizer/lease suites pass 13/9/12 cases. This tested scope does not replace review of an authentic historical deployed schema or production cutover authorization. The synthetic rehearsal above is scoped evidence only; an authentic deployed-schema upgrade and rollback comparison remain pending. Canonical projection source-audit/semantic fields must be reviewed separately: unknown legacy source timestamps must not be fabricated from local delivery/creation time. Evidence comparison matches the existing EF binary timestamp converter's 100-microsecond storage precision without modifying original sealed payloads or hashes.

## Eleven legacy table aliases

Unrelated entity types previously collided on default table names in the integrated model. They are not intentional table splitting. Explicit aliases now separate these legacy owners; no entity, column, index or relationship was removed for this repair.

| Legacy entity owner | Explicit table | Canonical counterpart remains unchanged |
|---|---|---|
| Finance.Treasury.BankAccount | FinanceTreasuryBankAccounts | Finance.CashManagement.BankAccount |
| Finance.Treasury.BankReconciliation | FinanceTreasuryBankReconciliations | Finance.CashManagement.BankReconciliation |
| Finance.Treasury.BankTransaction | FinanceTreasuryBankTransactions | Finance.CashManagement.BankTransaction |
| Platform.Admin.AuditLog | PlatformAdminAuditLogs | Finance.Common.AuditLog |
| Platform.Admin.Role | PlatformAdminRoles | HR.Users.Role |
| Platform.Admin.User | PlatformAdminUsers | HR.Users.User |
| Platform.Notifications.NotificationTemplate | PlatformNotificationTemplates | Finance.Common.NotificationTemplate |
| Inventory.WarehouseManagement.Warehouse | InventoryWarehouseManagementWarehouses | Inventory.Common.Warehouse |
| Manufacturing.Scheduling.ProductionSchedule | ManufacturingSchedulingProductionSchedules | Manufacturing.WorkOrders.ProductionSchedule |
| Purchasing.Receiving.PurchaseReceipt | PurchasingReceivingReceipts | Purchasing.PurchaseOrders.PurchaseReceipt |
| Purchasing.Receiving.PurchaseReceiptLine | PurchasingReceivingReceiptLines | Purchasing.PurchaseOrders.PurchaseReceiptLine |

Mappings are in the [Treasury configurations](<../src/Modules/Finance.Treasury/EntityConfigurations/TreasuryConfigurations.cs>), [Admin configurations](<../src/Modules/Platform.Admin/EntityConfigurations/AdminConfigurations.cs>), [Notifications configurations](<../src/Modules/Platform.Notifications/EntityConfigurations/NotificationsConfigurations.cs>), [WarehouseManagement configurations](<../src/Modules/Inventory.WarehouseManagement/EntityConfigurations/WarehouseManagementConfigurations.cs>), [Scheduling configurations](<../src/Modules/Manufacturing.Scheduling/EntityConfigurations/SchedulingConfigurations.cs>), and [Receiving configurations](<../src/Modules/Purchasing.Receiving/EntityConfigurations/ReceivingConfigurations.cs>).

**Do not blindly rename canonical tables to these aliases.** The preceding integrated model was invalid sharing, not evidence that a canonical table belongs to the legacy entity. Establish authority for existing rows, tenant/company scope, identities, and dependent foreign keys. An approved deployment may require new tables, scoped copying/transformation and FK remapping; a rename is appropriate only when the old table is proven exclusively owned by that legacy type. Preserve canonical rows and historical identities. Review default PK/index/FK name changes, dependent FK targets, raw SQL/report references, and rollback/data reconciliation for every provider.

## Nine scoped Controlling foreign-key removals

Three legacy modules no longer obtain Controlling implementation types transitively through ChartOfAccounts. The following external typed navigations and corresponding relationships were removed. All nullable scalar IDs remain; explicit indexes preserve the indexes formerly supplied by EF relationship conventions.

| Dependent entity | Retained column | Former principal |
|---|---|---|
| Finance.FixedAssets.AssetTransfer | FromCostCenterId | Finance.Controlling.CostCenter.Id |
| Finance.FixedAssets.AssetTransfer | ToCostCenterId | Finance.Controlling.CostCenter.Id |
| Finance.Intercompany.IntercompanyTransactionLine | SourceCostCenterId | Finance.Controlling.CostCenter.Id |
| Finance.Intercompany.IntercompanyTransactionLine | TargetCostCenterId | Finance.Controlling.CostCenter.Id |
| Finance.Intercompany.IntercompanyTransactionLine | SourceProfitCenterId | Finance.Controlling.ProfitCenter.Id |
| Finance.Intercompany.IntercompanyTransactionLine | TargetProfitCenterId | Finance.Controlling.ProfitCenter.Id |
| Finance.AccountsPayable.ExpenseClaimLine | CostCenterId | Finance.Controlling.CostCenter.Id |
| Finance.AccountsPayable.ExpenseClaimLine | ProfitCenterId | Finance.Controlling.ProfitCenter.Id |
| Finance.AccountsPayable.ExpenseClaimLine | InternalOrderId | Finance.Controlling.InternalOrder.Id |

Review exactly these nine logical FK drops against any snapshot containing the old relationships; resolve physical constraint/schema/table names from the deployed model. The first six relationships were optional conventions; the last three explicitly used Restrict. This scoped change does not require column or index drops, new Controlling implementation references, or deletion of unrelated relationships. Other owners' separately documented FK removals must be reviewed independently, including [Chart accounting migration notes](<../src/Modules/Finance.ItemAccounting/README.md>).

After authorized FK removal, the database no longer guarantees target existence or blocks target deletion through these relationships. Preserve historical IDs. Future eligibility and tenant/company checks must use owner contracts and ModuleMessenger-fed local projections; public lookup/hydration belongs to the owning module. Do not replace the dependency with synchronous cross-owner entity queries or trust arbitrary IDs.

## Version and catalog backfill

- Existing masters retain identity and receive the portable positive application-managed Version concurrency token. The CLR initial value is not a backfill of stored rows. Review provider DDL/defaults, initialize existing source versions consistently, and ensure every owning mutation advances its source clock. Preserve any already-established higher versions; never reset clocks during replay.
- Export existing owner facts, including inactive records and tombstones. Bootstrap uses fresh event IDs with unchanged source versions. Installing consumers does not export historical records. Establish a consistent snapshot boundary plus delta replay; offset pagination alone cannot prove a concurrent rebuild complete.
- Unknown, stale or wrong-scope references remain pending/ineligible, not fabricated valid references. Test stale/duplicate/concurrent delivery, rollback, offline catch-up and retirement before enabling dependent selection/readiness.
- Catalog conversion backfill must populate CompanyId from authoritative item ownership, ItemScopeId from ItemId or Guid.Empty, and PairUomLowId/PairUomHighId using **.NET Guid.CompareTo ordering**, as described in the [inventory catalog notes](<../src/Modules/Inventory.Common/Setup/README.md>). Do not substitute textual UUID order, SQL Server uniqueidentifier comparison, or raw-byte order without proving equivalence. Resolve duplicate globals and opposing-direction ambiguities before enforcing the canonical non-null scope/pair unique index. Preserve warehouse/location/bin IDs and parent relationships.

## Legacy GL and costing data

Follow the [accounting migration notes](<../src/Modules/Finance.ItemAccounting/README.md>) and [costing slice notes](<../src/Modules/Inventory.Costing/README.md>).

- Add explicit AllowedRolesJson policy to existing accounts. Empty legacy policy is not authorization for every role. Finance must approve category/control compatibility, currency and scope before accounts become eligible.
- Backfill read-only legacy Item/ItemGroup GL IDs into finance-owned released profiles and dated assignments, preserving role meanings, source identity/version, audit and tenant/company. Preserve warehouse InventoryAsset override priority. Unresolved IDs are remediation errors, not permission to fall back. Use one authoritative writer and a reviewed compatibility cutoff; archive old mappings without deleting history.
- Preserve existing StandardCostVersion identities. Legacy costs lacking currency, exact policy/part source pins, canonical UOM or approval/effectivity evidence cannot claim readiness. Do not infer zero cost, silently approve historical rows, or rewrite approved economics.
- Define explicit costing policy, approved standard-cost evidence and rates under their owning modules. Legacy hourly/text rates are not authoritative Labor/Machine/Overhead rates. No backfill or setup preview may alter cost layers, quantities, running costs, account balances or journals.
- Manufacturing released output must have explicit canonical OutputUomId, positive OutputBaseQuantity, valid factor/evidence and exact source pins. Empty legacy output fields block estimates; do not manufacture conversions or executable eligibility from historical snapshots.

## New shapes and durable infrastructure

Inventory/revision, finance posting, costing and manufacturing setup add distinct owner-managed shapes: draft/approved/released definitions, effective assignments/policies/rates, immutable release/snapshot evidence, local reference projections with independent source clocks, deduplication receipts, concurrency guards, readiness/operation records and durable HTTP idempotency. Review each owning registration and table definition; do not merge different owners merely because CLR type names resemble one another. Historical snapshots and approved economics remain immutable.

Review new required columns and defaults against existing rows, unique indexes and nullable/global scopes, decimal precision, GUID storage conventions, audit timestamps and optimistic concurrency. Catalog/reference clocks and readiness publication clocks are not interchangeable; preserve the exact producer/consumer contract pins and versioned replay identities.

The host EF10-native messaging storage adapter bypasses older package query methods referencing an EF type removed in EF10. It retains ModuleMessenger entities and semantics; modules remain on Contracts **1.0.1**. This is not permission to replace durable storage with memory, alter historical event identities, or move implementation packages into modules. Review the retained outbox, immutable event log, sequence head, consumer offsets, leases/retries and atomic business-transaction publication with real relational tests. See the [client integration note](<Setup-Client-Guide.md>) and [messaging checklist](<Module-Messaging.md>).

## Narrow canonical audit retention repair

Physical SQL Server DDL exposed a second path into canonical Finance.Common.AuditLog: Tenant → AuditLog and Tenant → Company → AuditLog, both formerly convention cascades. The [canonical AuditLog configuration](<../src/Modules/Finance.Common/EntityConfigurations/BaseEntityConfiguration.cs>) now explicitly maps both existing TenantId and CompanyId FKs with NoAction. No columns, indexes, entities or relationships were removed, and the Platform.Admin alias is unaffected. Review drop/recreate of these two existing FK constraints with NO ACTION, preserving historical audit records. Physical tenant/company deletion now requires an explicit authorized retention/remediation decision instead of deleting audit history; soft archive remains separate. Verify the final physical SQL Server rerun rather than treating this source change as certification.

The same actual DDL failure subsequently identified canonical Finance.Common.DocumentAttachment ownership paths through Tenant and Company. Its exact configuration now also retains both existing ownership FKs with NoAction. Review these two additional FK action changes; attachment metadata and stored-file retention require explicit authorized cleanup before physical tenant/company deletion, not implicit cascading deletion. Scalars, indexes and unrelated document relationships remain intact.

A read-only [cascade graph diagnostic](<../tests/OberstoneERP.Setup.IntegrationTests/CascadeDiagnostics.cs>) can inspect the SQL Server model without opening a connection. It counts only database Cascade/SetNull edges, prints competing FK paths and cycle findings, and flags traversal truncation explicitly. It does not change mappings or replace actual physical DDL verification.

## Fixed SQL Server cascade compatibility allowlist

The [SQL Server policy](<../OberstoneERP/Setup/SqlServerCascadeCompatibility.cs>) contains **121 fixed FK tuples**, selected offline from all 444 original physical Cascade/SetNull edges. The selection is inclusion-minimal under this reviewed policy, not globally minimum. Removing any one override from the accepted set restores a graph conflict. The host applies it only after all owner mappings in its SQL Server branch. PostgreSQL/MySQL and module definitions are not adapted by this policy.

Every entry must match exactly one dependent CLR type, principal CLR type and FK property and the expected original behavior; drift fails before changes. New unlisted cascade conflicts fail graph validation rather than being disabled automatically. Cascade becomes ClientCascade; SetNull becomes ClientSetNull. All FK constraints, scalar columns, tables and indexes remain. Existing canonical AuditLog/DocumentAttachment and reviewed BOM NoAction retention mappings are not overridden.

**Loaded/tracked** client delete/null semantics are retained; this does not preserve database cascade deletion for unloaded dependents, ExecuteDelete, external SQL or other clients. Those deletes now require explicit scoped loading/cleanup and may be blocked by retained NO ACTION FKs. Rehearse cleanup/ordering, test retained history and authorization, and review provider migration scripts for action-only drop/recreate of every listed FK. This is a schema action change, not a database migration already applied.

The following complete action-review manifest uses CLR names with the common `OberstoneERP.Modules.` prefix omitted. Every property is a single-column existing FK. Principal types and exact expected actions are also enforced in the source manifest.

| Dependent CLR owner/entity | FK property | Principal CLR owner/entity | Original → SQL client action |
|---|---|---|---|
| Finance.AccountsPayable.Entities.ExpenseClaimLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsPayable.Entities.VendorDebitNoteLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsPayable.Entities.VendorInvoiceLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsPayable.Entities.VendorPaymentAllocation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsPayable.Entities.VendorReturnLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsReceivable.Entities.CustomerCreditNoteLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsReceivable.Entities.CustomerInvoiceLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsReceivable.Entities.CustomerPaymentAllocation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.AccountsReceivable.Entities.DunningRunLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Budgeting.Entities.Budget | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Budgeting.Entities.BudgetLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Budgeting.Entities.BudgetScenarioLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.CashManagement.Entities.BankReconciliation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.CashManagement.Entities.BankTransaction | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.ChartOfAccounts.Entities.ClosingTask | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.ChartOfAccounts.Entities.DimensionSetEntry | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.ChartOfAccounts.Entities.FinancialDimensionValue | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.ChartOfAccounts.Entities.FiscalPeriod | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.ChartOfAccounts.Entities.JournalEntryLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.DocumentNote | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.DocumentTag | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.DocumentTagAssignment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.FinancialReportDefinition | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.NotificationTemplate | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Common.Entities.Site | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.FinancialReporting.Entities.ReportLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.FixedAssets.Entities.AssetDepreciation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.FixedAssets.Entities.AssetLeaseScheduleLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.FixedAssets.Entities.AssetSplitLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.FixedAssets.Entities.CIPCostEntry | CurrencyId | Finance.Common.Entities.Currency | Cascade → ClientCascade |
| Finance.FixedAssets.Entities.CIPCostEntry | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Intercompany.Entities.ConsolidationEntry | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Intercompany.Entities.ConsolidationGroupCompany | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Intercompany.Entities.ConsolidationRule | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Intercompany.Entities.IntercompanyTransactionLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.MultiCurrency.Entities.RevaluationLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Taxes.Entities.TaxGroupLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Taxes.Entities.TaxRate | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Taxes.Entities.TaxReportBox | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Taxes.Entities.TaxRule | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.BankDepositLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.BankStatementLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.CashPoolingAccount | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.InvestmentTransaction | CompanyId | Finance.Common.Entities.Company | Cascade → ClientCascade |
| Finance.Treasury.Entities.InvestmentTransaction | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.Loan | LoanPayableAccountId | Finance.ChartOfAccounts.Entities.Account | Cascade → ClientCascade |
| Finance.Treasury.Entities.LoanCovenant | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.LoanScheduleLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.LoanTransaction | CompanyId | Finance.Common.Entities.Company | Cascade → ClientCascade |
| Finance.Treasury.Entities.LoanTransaction | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.PettyCashAccount | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.PettyCashTransaction | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Finance.Treasury.Entities.TreasuryPosition | BankAccountId | Finance.Treasury.Entities.BankAccount | Cascade → ClientCascade |
| Finance.Treasury.Entities.TreasuryPosition | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Benefits.Entities.BenefitClaim | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Benefits.Entities.BenefitEnrollment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Employees.Entities.DepartmentCostCenterAssignment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Employees.Entities.EmployeeCostCenterAssignment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Organization.Entities.Position | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Payroll.Entities.PaySlip | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Payroll.Entities.PayrollLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Performance.Entities.Goal | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Recruitment.Entities.Interview | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Recruitment.Entities.JobApplication | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Recruitment.Entities.OfferLetter | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Training.Entities.TrainingEnrollment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Training.Entities.TrainingSession | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| HR.Users.Entities.UserRoleAssignment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.Items.Entities.Item | CurrentRevisionId | Inventory.Items.Entities.ItemRevision | SetNull → ClientSetNull |
| Inventory.LotSerial.Entities.ItemLotTemplate | GlobalLotSequenceId | Inventory.LotSerial.Entities.GlobalLotSequence | SetNull → ClientSetNull |
| Inventory.LotSerial.Entities.SerialNumber | ParentSerialId | Inventory.LotSerial.Entities.SerialNumber | SetNull → ClientSetNull |
| Inventory.PhysicalCount.Entities.PhysicalCountLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.Receiving.Entities.GoodsReceiptLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.Shipping.Entities.ShipmentLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.Transfers.Entities.StockTransferLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.WarehouseManagement.Entities.BinLocation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Inventory.WarehouseManagement.Entities.BinLocation | ZoneId | Inventory.WarehouseManagement.Entities.WarehouseZone | SetNull → ClientSetNull |
| Inventory.WarehouseManagement.Entities.WarehouseZone | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Common.Entities.Resource | PrimaryResourceGroupId | Manufacturing.Common.Entities.ResourceGroup | SetNull → ClientSetNull |
| Manufacturing.Engineering.Entities.ECOLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.MRP.Entities.MRPActionMessage | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.MRP.Entities.MRPPlanDetail | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Maintenance.Entities.MaintenanceWorkOrder | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Scheduling.Entities.ScheduleLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Transactions.Entities.LaborTransaction | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Transactions.Entities.MaterialIssueLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Transactions.Entities.TimeAndExpenseEntry | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.Transactions.Entities.WorkOrderProgress | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.WorkOrders.Entities.ProductionScheduleEntry | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.WorkOrders.Entities.ProductionScheduleEntry | WorkOrderOperationId | Manufacturing.WorkOrders.Entities.WorkOrderOperation | SetNull → ClientSetNull |
| Manufacturing.WorkOrders.Entities.WorkOrderComponent | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Manufacturing.WorkOrders.Entities.WorkOrderOperation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Admin.Entities.RolePermission | RoleId | Platform.Admin.Entities.Role | Cascade → ClientCascade |
| Platform.Admin.Entities.RolePermission | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Admin.Entities.UserRole | RoleId | Platform.Admin.Entities.Role | Cascade → ClientCascade |
| Platform.Admin.Entities.UserRole | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.DocumentManagement.Entities.DocumentVersion | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Integration.Entities.IntegrationLog | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.ProjectManagement.Entities.ProjectResource | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.ProjectManagement.Entities.ProjectTask | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Reporting.Entities.ReportParameter | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Workflow.Entities.Approval | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Platform.Workflow.Entities.WorkflowStep | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Purchasing.Contracts.Entities.ContractLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Purchasing.Contracts.Entities.ContractRelease | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Purchasing.Receiving.Entities.PurchaseReceiptLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Purchasing.Requisitions.Entities.RequisitionApproval | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Purchasing.Requisitions.Entities.RequisitionLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.CAPA.Entities.CAPAInvestigation | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.Calibration.Entities.CalibrationRecord | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.Common.Entities.QualityInspectionPlanTest | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.Common.Entities.QualityTestOption | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.ControlPlans.Entities.ControlPlanCharacteristic | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.Inspections.Entities.QualityInspectionPlanAssignment | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.Inspections.Entities.QualityInspectionResult | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.NonConformance.Entities.NonConformance | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Quality.NonConformance.Entities.NonConformanceDisposition | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Sales.Invoicing.Entities.InvoiceLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Sales.Returns.Entities.ReturnLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Sales.Returns.Entities.SalesReturn | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |
| Sales.Shipping.Entities.DeliveryLine | TenantId | Finance.Common.Entities.Tenant | Cascade → ClientCascade |

## Additional approved setup schema review

The subsequent approved setup additions also require an explicit reviewed migration; owner unit tests and fresh test schemas do not perform this rollout:

- Purchasing supplier/service catalogs and local references/bootstrap audits. Preserve the canonical AccountsPayable Vendor authority; supply suppliers are independent setup identities, not a table rename or vendor backfill.
- Cost-adjustment-type reason/archive fields, Finance-owned dated adjustment posting policies and type references. Preserve historical `DefaultOffsetAccountId` without permitting it as a second writable GL authority.
- Authoritative company currency scalars in consumer projections and richer exact part/type/company/currency readiness evidence. Legacy null remains unknown; same-version receipts/upsert guards must not be bypassed to fabricate hydration.
- Items durable activation operations/attempts/selection guards and revision ECO execution receipts; BOM release-operation action/reason and change execution receipts; Routing subcontract quote selections and canonical authority-digest receipts; Engineering approved command/provenance and execution receipts. Preserve all released snapshots, approved economics and command histories.
- BOM's nullable `ReleasedSourceVersion`/`ReleasedEventJson` and Routing's nullable `ReleasedEventJson` retain the **actual original concrete published release envelope**, captured atomically on genuine new releases. Review additive column DDL and immutable retention. An older BOM snapshot lacking its original header release version/envelope remains `FrozenSourceUnknown`; do not infer `currentVersion - 1`, re-release it, or fabricate timestamps/evidence. Any historical envelope recovery requires separately reviewed authoritative retained records.
- Root rebuild operation/audit/owner cursor/evidence/tenant-gate infrastructure, durable epoch claims/prepared gates, the single tenant visibility pointer, generation delivery receipts and sealed immutable export state/chunks/facts. Owner projection generation-key conversion is a separately reviewed schema change: scoped PK/indexes must include the generation, while all business masters, ECO/activation receipts and immutable histories retain their existing keys. Existing projection rows require an explicitly authorized positive initial-generation backfill; CLR defaults do not migrate stored rows. Review the additional v2 bridge/owner-work, initial/final drainage, source-only prepared/final, sealed dataset and immutable final-barrier/abort evidence tables. The actual twelve-owner protocol and authenticated durable-mailbox transport are registered and pass the complete Debug/Release suites. Ordinary consumers retain original offsets, defer globally under any tenant owner fence and resume via native boot/wake/periodic delivery; source outbox completion does not mean consumer-applied. Missing native batch rows/head disagreement fail closed. Neither protocol tests nor source exports authorize generic deletion, receipt reset, SDK offset changes or production schema updates.

Frozen subcontract offerings use explicit quote IDs/source versions, UnitService price/quantity, matching canonical UOM/base currency and effectivity evidence. New offerings do not rewrite old releases. Actual dispatch, PO, receipt, GL or stock execution is not inferred from these definitions.

## Physical DDL and release gates

1. Capture the final integrated model and approved migration diff; compare with the actual deployed application schema without applying changes during review.
2. Verify physical create/upgrade DDL on dedicated disposable databases for all supported providers. SQL Server checks multiple cascade paths for both Cascade and SetNull actions; model generation can pass while DDL fails. Make only owner-reviewed, narrow changes to physically impossible relationships. Do not blanket-disable Tenant or parent cascades.
3. Check filtered-index SQL per provider and MySQL/MariaDB string/index limits. Provider adaptations must preserve index predicates and constraints; do not silently remove uniqueness or expand indexed text beyond supported limits.
4. Rehearse reviewed create/copy/remap/backfill steps with identity, scope, count and referential reconciliation, canonical-table preservation, and rollback/recovery. Document intentional semantic differences, especially removed FK enforcement and any NoAction delete constraints.
5. Run final integrated HTTP journeys, transaction/outbox rollback, deduplication, concurrency, scope rejection, replay and provider tests. Record actual pass/fail/skip outcomes; a skipped provider is not certified.
6. Configure production authentication, review permissions, complete owner exports/replay and inspect readiness before feature enablement. Startup must not seed, auto-migrate, or access an application database as a test fixture.
