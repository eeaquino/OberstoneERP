# OberstoneERP — Modules & Capabilities Overview

> **Generated:** 2026-07-14  
> **Purpose:** Complete inventory of all modules and their capabilities for architectural review.  
> **Total Modules:** 77 | **Total Entities:** ~250+

---

## Architecture Summary

| Layer | Technology |
|---|---|
| Framework | .NET 11 with runtime async — ASP.NET Core Web API |
| API Pattern | [FastEndpoints](https://fast-endpoints.com/) (REPR pattern) |
| ORM | Entity Framework Core 10.0 |
| Database Support | SQL Server, PostgreSQL, MySQL/MariaDB (GUID-storage abstraction) |
| Multi-Tenancy | `Tenant` → `Company` → transactional entities (every entity carries `TenantId` + `CompanyId`) |
| Architecture Style | Modular Monolith — 77 class library projects, each a vertical slice with `Entities/`, `EntityConfigurations/`, `DependencyInjection.cs` |
| Module Messaging | Anoi.ModuleMessenger 1.0.2 — shared-context transactional outbox, permanent event log, per-module consumer watermarks; [mandatory setup and rules](docs/Module-Messaging.md) |
| Solution Format | `OberstoneERP.slnx` (new .NET solution file format) |

### Base Entity (`Finance.Common.Entities.BaseEntity`)
All entities inherit: `Guid Id` (UUID v7), `TenantId`, `CreatedAt/By`, `ModifiedAt/By`, `IsDeleted`, `DeletedAt/By`, `RowVersion`

---

## 🔵 Finance (14 Modules) — Core Accounting & Financials

### Finance.Common
**Purpose:** Shared financial foundation — multi-tenancy, organizational hierarchy, document management, notifications, audit.

| Entity | Description |
|---|---|
| `Tenant` | Top-level tenant/organization |
| `Company` | Legal entity under a tenant |
| `Site` | Physical location |
| `Currency` | Currency definition |
| `ExchangeRate` | Currency exchange rates |
| `PaymentTerms` | Net 30, 2/10 Net 30, etc. |
| `PaymentMethod` | Wire, ACH, check, etc. |
| `ApprovalWorkflow` / `ApprovalStep` / `ApprovalTask` | Multi-step approval engine |
| `AuditLog` | System-wide audit trail |
| `DocumentAttachment` / `DocumentNote` / `DocumentTag` | Document metadata |
| `NotificationTemplate` | Email/SMS/InApp templates |
| `FinancialReportDefinition` | Report metadata |

### Finance.ChartOfAccounts
**Purpose:** General ledger structure — accounts, dimensions, fiscal calendars, journal infrastructure.

| Entity | Description |
|---|---|
| `Account` | GL account (natural account) |
| `AccountType` | Asset / Liability / Equity / Revenue / Expense (with normal balance: Debit/Credit) |
| `AccountGroup` | Hierarchical grouping of accounts |
| `AccountSegment` | Chart segment definitions |
| `FinancialDimension` / `FinancialDimensionValue` | Analysis dimensions (department, project, region, etc.) |
| `DimensionSet` / `DimensionSetEntry` | Sets of dimension values applied to transactions |
| `NumberSequence` | Auto-numbering for vouchers, invoices, etc. |
| `FiscalYear` / `FiscalPeriod` | Fiscal calendar with period status |
| `JournalEntry` / `JournalEntryLine` | Generic journal entries (Draft→Approved→Posted→Reversed) |
| `RecurringJournalTemplate` | Recurring/auto-reversing journal templates |
| `ClosingChecklist` / `ClosingTask` | Period-end closing procedures |

### Finance.GeneralLedger
**Purpose:** Core GL posting engine and balance management.

| Entity | Description |
|---|---|
| `JournalEntry` / `JournalEntryLine` | GL journal with workflow |
| `FiscalYear` / `FiscalPeriod` | Period management |
| `AccountBalance` | Period/Year-to-date balances per account + dimensions |

### Finance.AccountsPayable
**Purpose:** Procure-to-Pay — vendor invoices, payments, returns, expense claims.

| Entity | Description |
|---|---|
| `Vendor` / `VendorGroup` | Vendor master data |
| `VendorInvoice` / `VendorInvoiceLine` | AP invoices |
| `VendorPayment` / `VendorPaymentAllocation` / `VendorPaymentBatch` | Payment processing and allocation to invoices |
| `VendorReturn` / `VendorReturnLine` | Goods returns to vendor |
| `VendorDebitNote` / `VendorDebitNoteLine` | Debit memos |
| `VendorContract` | Recurring/bracket pricing contracts |
| `VendorStatementReconciliation` | Vendor statement matching |
| `ExpenseClaim` / `ExpenseClaimLine` | Employee expense reimbursements |

### Finance.AccountsReceivable
**Purpose:** Order-to-Cash — customer invoices, payments, collections, credit management.

| Entity | Description |
|---|---|
| `Customer` / `CustomerGroup` | Customer master data |
| `CustomerInvoice` / `CustomerInvoiceLine` | AR invoices |
| `CustomerPayment` / `CustomerPaymentAllocation` | Cash application |
| `CustomerRefund` | Refund processing |
| `CustomerCreditNote` / `CustomerCreditNoteLine` | Credit memos |
| `CustomerStatement` | Customer statements |
| `AgingSnapshot` | AR aging buckets |
| `BadDebtWriteOff` | Write-off processing |
| `DunningLevel` / `DunningRun` / `DunningLine` | Collection dunning letters (multi-level) |
| `StatementRun` | Statement generation runs |

### Finance.Budgeting
**Purpose:** Budget formulation, approval, and control.

| Entity | Description |
|---|---|
| `Budget` / `BudgetLine` / `BudgetVersion` | Budget header, lines, versioning |
| `BudgetScenario` / `BudgetScenarioLine` | What-if scenarios |
| `BudgetTransfer` | Inter-budget transfers |
| `BudgetReservation` | Encumbrance/pre-encumbrance |
| `BudgetControlRule` | Tolerance and enforcement rules |

### Finance.Controlling
**Purpose:** Managerial accounting — cost centers, profit centers, internal orders, cost allocations.

| Entity | Description |
|---|---|
| `CostCenter` / `ProfitCenter` | Organizational cost/profit objects |
| `CostElement` | Primary/secondary cost elements |
| `ActivityType` | Activity-based costing types |
| `InternalOrder` | Internal orders (capex, events, etc.) |
| `AllocationCycle` / `CostAllocationRule` / `CostAllocationRun` / `CostAllocationTarget` | Cost distribution/assessment cycles |
| `CostingVersion` | Costing scenario versions |
| `OverheadRate` | Overhead absorption rates |
| `StatisticalKeyFigure` / `StatisticalKeyFigureValue` | Non-financial metrics (headcount, sqft, etc.) |
| `ItemCost` / `ItemCostHistory` | Product cost rollup |
| `Variance` | Cost variance analysis |

### Finance.FixedAssets
**Purpose:** Asset lifecycle — acquisition, depreciation, disposal, leasing, CIP.

| Entity | Description |
|---|---|
| `Asset` / `AssetCategory` / `AssetComponent` | Fixed asset master |
| `AssetDepreciation` | Depreciation runs and schedules |
| `AssetDisposal` / `AssetTransfer` / `AssetRevaluation` / `AssetSplit` / `AssetImpairment` | Asset transactions |
| `AssetInsurance` | Insurance tracking |
| `AssetLease` / `AssetLeaseScheduleLine` | IFRS 16 / ASC 842 lease accounting |
| `AssetMaintenanceSchedule` | Maintenance scheduling |
| `CIPAsset` / `CIPCostEntry` | Construction-in-Progress tracking |
| `DepreciationMethod` | Straight-line, declining balance, etc. |

### Finance.Taxes
**Purpose:** Tax configuration, calculation, and compliance.

| Entity | Description |
|---|---|
| `TaxCode` / `TaxRate` | Tax rate master |
| `TaxGroup` / `TaxGroupLine` | Combined tax groups |
| `TaxJurisdiction` | Geographic tax authorities |
| `TaxRule` | Taxability rules |
| `TaxTransaction` | Tax audit trail |
| `TaxFiling` / `TaxReturnPeriod` | Tax return filings |
| `TaxReportBox` | Reporting box mappings |
| `TaxExemptionCertificate` | Customer exemption certificates |
| `TaxAudit` | Tax audit support |

### Finance.Treasury
**Purpose:** Cash, bank, investments, loans, and liquidity management.

| Entity | Description |
|---|---|
| `BankAccount` / `BankTransaction` / `BankReconciliation` / `BankStatement` / `BankStatementLine` | Bank account management |
| `BankDeposit` / `BankFee` | Deposit and fee tracking |
| `Loan` / `LoanTransaction` / `LoanScheduleLine` / `LoanCovenant` | Debt management |
| `Investment` / `InvestmentTransaction` | Investment tracking |
| `CashFlowCategory` / `CashFlowForecast` | Cash flow forecasting |
| `CashPooling` / `CashPoolingAccount` | Cash concentration |
| `PettyCashAccount` / `PettyCashTransaction` | Petty cash |
| `TreasuryPosition` | Treasury position reporting |

### Finance.Intercompany
**Purpose:** Intercompany transactions and financial consolidation.

| Entity | Description |
|---|---|
| `IntercompanyAgreement` | IC trading agreements |
| `IntercompanyTransaction` / `IntercompanyTransactionLine` | IC journal entries |
| `ConsolidationGroup` / `ConsolidationCompany` / `ConsolidationRule` | Consolidation setup |
| `ConsolidationRun` / `ConsolidationEntry` | Consolidation execution |

### Finance.CashManagement
**Purpose:** Bank reconciliation and cash positioning.

| Entity | Description |
|---|---|
| `BankAccount` | Bank account master |
| `BankTransaction` | Bank transaction import |
| `BankReconciliation` | Bank reconciliation |
| `CashForecast` | Short-term cash forecast |

### Finance.FinancialReporting
**Purpose:** Financial statement generation.

| Entity | Description |
|---|---|
| `FinancialReport` | Balance Sheet, P&L, Cash Flow, Trial Balance, Aged AR/AP |
| `ReportLine` | Report row definitions |
| `ReportTemplate` | Reusable report templates |

### Finance.MultiCurrency
**Purpose:** Foreign currency revaluation and translation.

| Entity | Description |
|---|---|
| `CurrencyExchangeRate` | Exchange rate table |
| `CurrencyRevaluation` / `CurrencyRevaluationLine` | Period-end revaluation |

---

## 🟢 HR (10 Modules) — Human Capital Management

### HR.Common
**Purpose:** Shared HR reference data.

| Entity | Description |
|---|---|
| `Department` | Department master |
| `JobTitle` | Job title catalog |

### HR.Employees
**Purpose:** Employee master data and lifecycle.

| Entity | Description |
|---|---|
| `Employee` | Employee record (hire/terminate dates, manager, employment type, gender) |
| `EmployeeCostCenterAssignment` | Employee-to-cost-center mapping |
| `DepartmentCostCenterAssignment` | Department-to-cost-center mapping |

### HR.Users
**Purpose:** User identity and access management.

| Entity | Description |
|---|---|
| `User` | System user (PasswordHash, WindowsSid for SSO, linked to Employee) |
| `Role` | Security role |
| `UserRoleAssignment` | User-role mapping |

### HR.Payroll
**Purpose:** Payroll processing and deductions.

| Entity | Description |
|---|---|
| `SalaryStructure` | Salary grades and structures |
| `PayrollRun` / `PayrollRunLine` | Payroll batch processing |
| `PaySlip` | Employee pay statements |
| `Deduction` | Tax, Social Security, Health Insurance, Pension, Garnishment, etc. |

### HR.Benefits
**Purpose:** Benefits administration.

| Entity | Description |
|---|---|
| `BenefitPlan` | Health, Dental, Vision, Life, Retirement, FSA, Stock Purchase, Wellness plans |
| `BenefitEnrollment` | Employee enrollments |
| `BenefitClaim` | Claim processing |

### HR.TimeAndAttendance
**Purpose:** Time tracking and leave management.

| Entity | Description |
|---|---|
| `TimeEntry` | Clock-in/out and timesheet entries |
| `AttendanceRecord` | Daily attendance |
| `LeaveType` | Vacation, sick, personal, etc. |
| `LeaveRequest` | Leave request/approval workflow |

### HR.Recruitment
**Purpose:** Talent acquisition.

| Entity | Description |
|---|---|
| `JobPosting` | Job advertisements |
| `JobApplication` | Candidate applications |
| `Interview` | Interview scheduling and feedback |
| `OfferLetter` | Offer generation |

### HR.Performance
**Purpose:** Performance management.

| Entity | Description |
|---|---|
| `PerformanceReview` | Review cycles |
| `Goal` | Individual/team goals |
| `KPI` | Key performance indicators |

### HR.Training
**Purpose:** Learning and development.

| Entity | Description |
|---|---|
| `TrainingCourse` | Course catalog |
| `TrainingSession` | Scheduled sessions |
| `TrainingEnrollment` | Employee enrollments |

### HR.Organization
**Purpose:** Organizational hierarchy and workforce planning.

| Entity | Description |
|---|---|
| `OrganizationUnit` | Hierarchical org: Company→Division→Department→Team→CostCenter→ProfitCenter |
| `Position` | Position management |
| `JobGrade` | Job grading structure |
| `HeadcountPlan` | Headcount budgeting |

---

## 🟡 Inventory (11 Modules) — Warehouse & Stock Management

### Inventory.Common
**Purpose:** Shared inventory infrastructure — warehouses, locations, transactions.

| Entity | Description |
|---|---|
| `Warehouse` | Warehouse master |
| `StorageLocation` | Storage location within warehouse |
| `StorageZone` | Zones (receiving, picking, bulk, etc.) |
| `StorageBin` | Individual bin locations |
| `UnitOfMeasure` / `UnitOfMeasureConversion` | UoM definitions and conversions |
| `InventoryTransaction` / `InventoryTransactionLine` / `InventoryTransactionType` | Inventory movement journal |
| `InventoryBalance` | On-hand quantity by location |

### Inventory.Items
**Purpose:** Item master and product data management.

| Entity | Description |
|---|---|
| `Item` | SKU master (serial/lot tracking, costing method, revision control, UoM, weight/volume) |
| `ItemGroup` | Item categorization |
| `ItemRevision` | Engineering revision tracking |
| `ItemBarcode` | Barcode/UPC/EAN codes |
| `ItemAlternative` | Substitute/alternate items |
| `ItemSite` | Site-level item settings |
| `ItemWarehouse` | Warehouse-level item settings |

### Inventory.LotSerial
**Purpose:** Lot and serial number tracking and traceability.

| Entity | Description |
|---|---|
| `LotNumber` | Lot master |
| `LotTransaction` | Lot movement history |
| `LotTrace` | Forward/backward lot traceability |
| `SerialNumber` | Serial number tracking |
| `GlobalLotSequence` | Global lot numbering |
| `ItemLotTemplate` | Lot attribute templates |
| `LotNumberTemplate` | Lot number format templates |

### Inventory.Costing
**Purpose:** Inventory valuation and cost management.

| Entity | Description |
|---|---|
| `InventoryCostLayer` | Cost layering (FIFO, LIFO, weighted average, specific) |
| `CostAdjustment` / `CostAdjustmentType` | Cost revaluation adjustments |
| `InventoryValueSnapshot` | Periodic valuation snapshots |
| `StandardCostVersion` | Standard cost versions |

### Inventory.CycleCount
**Purpose:** Cycle counting and physical inventory.

| Entity | Description |
|---|---|
| `CycleCountPlan` / `CycleCountPlanLine` | Cycle count schedule |
| `CycleCountSession` / `CycleCountSessionLine` | Active count sessions |
| `PhysicalInventoryPlan` / `PhysicalInventorySession` / `PhysicalInventorySessionLine` | Full physical counts |

### Inventory.Replenishment
**Purpose:** Inventory replenishment and Kanban.

| Entity | Description |
|---|---|
| `ReplenishmentRule` | Min/max, ROP, EOQ rules |
| `DemandHistory` | Historical demand data |
| `KanbanBoard` / `KanbanCard` | Kanban pull system |
| `ReplenishmentEvent` | Replenishment triggers |

### Inventory.WarehouseManagement
**Purpose:** Advanced warehouse operations.

| Entity | Description |
|---|---|
| `Warehouse` / `Zone` / `BinLocation` | WMS location hierarchy (aisle/rack/shelf, weight/volume limits) |

### Inventory.Receiving
**Purpose:** Inbound goods receipt.

| Entity | Description |
|---|---|
| `GoodsReceipt` / `GoodsReceiptLine` | Receipt with inspection results |

### Inventory.Shipping
**Purpose:** Outbound shipping.

| Entity | Description |
|---|---|
| `Shipment` / `ShipmentLine` | Shipment processing |
| `Carrier` | Carrier master |

### Inventory.Transfers
**Purpose:** Inter-warehouse stock transfers.

| Entity | Description |
|---|---|
| `StockTransfer` / `StockTransferLine` | Warehouse-to-warehouse transfers |

### Inventory.PhysicalCount
**Purpose:** Physical inventory counting.

| Entity | Description |
|---|---|
| `PhysicalCount` / `PhysicalCountLine` | System vs counted quantity with variance |

---

## 🟠 Manufacturing (11 Modules) — Production & Shop Floor

### Manufacturing.Common
**Purpose:** Shared manufacturing foundation — work centers, resources, calendars.

| Entity | Description |
|---|---|
| `WorkCenter` | Work center / machine group |
| `Resource` | Machine / Labor / Tool / Fixture (capacity, efficiency, cost rate) |
| `ResourceGroup` | Resource grouping |
| `ResourceCapability` / `Capability` | Resource skill/capability matrix |
| `OperationMaster` | Standard operation library |
| `ManufacturingCalendar` / `CalendarException` | Shop calendar |
| `Shift` | Shift definitions |
| `ResourceCalendarAssignment` | Resource-to-calendar assignment |

### Manufacturing.BillOfMaterials
**Purpose:** BOM management — manufacturing, engineering, planning, service, phantom BOMs.

| Entity | Description |
|---|---|
| `BillOfMaterial` | BOM header (Manufacturing/Engineering/Planning/Service/Phantom types) |
| `BOMComponent` | Component line (Component/SubAssembly/ByProduct/CoProduct/Option, scrap%, backflush, reference designator) |
| `BOMAlternateComponent` | Alternate/substitute components |

### Manufacturing.Routing
**Purpose:** Production routing and operations sequencing.

| Entity | Description |
|---|---|
| `RoutingHeader` | Primary/alternate routings with versioning, lot size ranges |
| `RoutingOperation` | Operation sequence with setup/run/queue/wait/move times, no-gap constraints |
| `OperationCapabilityRequirement` | Capability requirements per operation |

### Manufacturing.WorkOrders
**Purpose:** Production order management and scheduling.

| Entity | Description |
|---|---|
| `WorkOrder` | Production order |
| `WorkOrderOperation` | Scheduled operations |
| `WorkOrderComponent` | Material requirements |
| `CapacityPlan` | Capacity plan |
| `ProductionSchedule` / `ProductionScheduleEntry` | Schedule entries |

### Manufacturing.MRP
**Purpose:** Material Requirements Planning.

| Entity | Description |
|---|---|
| `MRPPlan` / `MRPPlanDetail` | MRP run results |
| `MRPConfiguration` | MRP parameters |
| `MRPActionMessage` | Action recommendations (expedite, defer, cancel) |
| `PeggingLink` | Supply-demand pegging |

### Manufacturing.Transactions
**Purpose:** Shop floor transactions and labor tracking.

| Entity | Description |
|---|---|
| `MaterialIssue` / `MaterialIssueLine` | Material issuance to work orders |
| `LaborTransaction` | Labor booking |
| `TimeAndExpenseEntry` | Time and expense recording |
| `WorkOrderProgress` | WO completion tracking |

### Manufacturing.Engineering
**Purpose:** Engineering change management.

| Entity | Description |
|---|---|
| `EngineeringChangeOrder` | ECO (Revision/Deviation/Substitution types) |
| `ECOLine` | ECO line items (BOM/Routing/Drawing/Specification changes) |
| `EngineeringChangeNotice` | ECN notifications |

### Manufacturing.CapacityPlanning
**Purpose:** Capacity planning and load analysis.

| Entity | Description |
|---|---|
| `WorkCenterCapacity` | Work center capacity definition |
| `CapacityLoad` | Capacity load by period |
| `CapacityCalendar` | Capacity calendar |

### Manufacturing.Scheduling
**Purpose:** Production scheduling engine.

| Entity | Description |
|---|---|
| `ProductionSchedule` / `ProductionScheduleLine` | Forward/Backward/Finite/Infinite scheduling |

### Manufacturing.Maintenance
**Purpose:** Equipment maintenance management.

| Entity | Description |
|---|---|
| `Equipment` | Equipment master |
| `MaintenancePlan` | Preventive/Predictive/Corrective/Condition-Based plans |
| `MaintenanceWorkOrder` | Maintenance WO |

---

## 🟣 Purchasing (9 Modules) — Procurement & Supply

### Purchasing.Common
**Purpose:** Shared procurement enums and types.

| Enum | Values |
|---|---|
| `PurchaseOrderStatus` | Draft, Pending Approval, Approved, Issued, Partially Received, Closed, Cancelled |
| `PurchaseQuoteStatus` | Draft, Sent, Received, Accepted, Rejected, Expired |
| `PurchaseOrderType` | Standard, Blanket, Contract, Drop Ship, Emergency |
| `PurchaseReceiptStatus` | Pending, Partially Received, Received, Inspected, Rejected |
| `VendorPricingType` | Fixed, Discount, Tiered, Contract |
| `ApprovedVendorItemStatus` | Active, Preferred, Conditional, Disqualified |
| `PriceListType` / `PriceListStatus` | Standard, Promotional, Contract / Active, Inactive, Expired |

### Purchasing.Vendors
**Purpose:** Vendor master extensions for procurement.

| Entity | Description |
|---|---|
| `VendorContact` | Vendor contact persons |
| `VendorPurchasing` | Purchasing-specific vendor settings |

### Purchasing.PurchaseOrders
**Purpose:** Purchase order management.

| Entity | Description |
|---|---|
| `PurchaseOrder` / `PurchaseOrderLine` | PO (Standard/Blanket/Contract/DropShip/Emergency) |
| `PurchaseReceipt` / `PurchaseReceiptLine` | Goods receipt against PO |

### Purchasing.PurchaseQuotes
**Purpose:** RFQ and vendor quotation management.

| Entity | Description |
|---|---|
| `RequestForQuote` / `RequestForQuoteLine` | RFQ header/lines |
| `RfqVendor` | Vendors invited to RFQ |
| `VendorQuote` / `VendorQuoteLine` | Vendor responses |

### Purchasing.ApprovedVendorItems
**Purpose:** Approved vendor list (AVL).

| Entity | Description |
|---|---|
| `ApprovedVendorItem` | Item-vendor approval (Active/Preferred/Conditional/Disqualified) |

### Purchasing.PriceLists
**Purpose:** Purchase price lists and volume discounts.

| Entity | Description |
|---|---|
| `PriceList` / `PriceListLine` | Vendor price lists |
| `VolumeDiscount` | Quantity break discounts |

### Purchasing.Requisitions
**Purpose:** Purchase requisition workflow.

| Entity | Description |
|---|---|
| `PurchaseRequisition` / `PurchaseRequisitionLine` | Internal requisition |
| `RequisitionApproval` | Approval workflow |

### Purchasing.Receiving
**Purpose:** Purchase order receiving with inspection.

| Entity | Description |
|---|---|
| `PurchaseReceipt` / `PurchaseReceiptLine` | Receipt with acceptance/rejection quantities |

### Purchasing.Contracts
**Purpose:** Purchase contracts and blanket orders.

| Entity | Description |
|---|---|
| `PurchaseContract` / `PurchaseContractLine` | Long-term supply contracts |
| `ContractRelease` | Releases against contracts |

---

## 🔴 Quality (6 Modules) — Quality Management

### Quality.Common
**Purpose:** Quality inspection plans and test definitions.

| Entity | Description |
|---|---|
| `QualityInspectionPlan` / `QualityInspectionPlanTest` | Inspection plan with test sequence |
| `QualityTestDefinition` | Test definition (Numeric/Text/Boolean/Radio/MultiSelect) |
| `QualityTestOption` | Selectable test option values |

### Quality.Inspections
**Purpose:** Quality inspections across the supply chain.

| Entity | Description |
|---|---|
| `QualityInspection` | Inspection record (from Work Orders, Purchase Receipts, Stock) |
| `QualityInspectionPlanAssignment` | Plan-to-item/vendor assignment |
| `QualityInspectionResult` | Test result recording |

### Quality.NonConformance
**Purpose:** Non-conformance reporting and disposition.

| Entity | Description |
|---|---|
| `NonConformance` | NCR (Critical/Major/Minor severity) |
| `NonConformanceDisposition` | Disposition: rework, scrap, return, use-as-is |

### Quality.CAPA
**Purpose:** Corrective and Preventive Action.

| Entity | Description |
|---|---|
| `CorrectiveAction` | CAPA action item |
| `CAPAInvestigation` | Root cause analysis with verification |

### Quality.ControlPlans
**Purpose:** Process control plans and sampling.

| Entity | Description |
|---|---|
| `ControlPlan` / `ControlPlanCharacteristic` | Control plan with spec limits, measurement methods |
| `SamplingRule` | AQL/statistical sampling rules |

### Quality.Calibration
**Purpose:** Measuring equipment calibration management.

| Entity | Description |
|---|---|
| `MeasuringEquipment` | Gauge/tool master |
| `CalibrationRecord` | Calibration history (pass/conditional/fail, tolerance tracking) |

---

## 🔵 Sales (9 Modules) — Order-to-Cash

### Sales.Common
**Purpose:** Shared sales enums.

| Enum | Values |
|---|---|
| `SalesOrderStatus` | Draft, Confirmed, Picked, Partially Shipped, Shipped, Invoiced, Cancelled |
| `SalesQuoteStatus` | Draft, Sent, Accepted, Rejected, Expired, Converted |
| `SalesOrderType` | Standard, Rush, Backorder, Consignment, Sample |
| `SalesShipmentStatus` | Pending, Picked, Packed, Shipped, Delivered |

### Sales.CRM
**Purpose:** Customer relationship management.

| Entity | Description |
|---|---|
| `CustomerContact` | Customer contact persons |
| `CustomerCRM` | CRM-specific customer settings |

### Sales.Orders
**Purpose:** Sales order management.

| Entity | Description |
|---|---|
| `SalesOrder` / `SalesOrderLine` | Sales order header/lines |
| `SalesShipment` / `SalesShipmentLine` | Outbound shipments |

### Sales.Quotes
**Purpose:** Sales quotation.

| Entity | Description |
|---|---|
| `SalesQuote` / `SalesQuoteLine` | Quote header/lines |

### Sales.PriceLists
**Purpose:** Customer-specific pricing.

| Entity | Description |
|---|---|
| `CustomerPriceList` / `CustomerPriceListItem` | Customer price agreements |
| `CustomerVolumeDiscount` | Quantity-based discounts |

### Sales.Invoicing
**Purpose:** Sales invoicing and credit memos.

| Entity | Description |
|---|---|
| `SalesInvoice` / `SalesInvoiceLine` | Invoice (tax, discount, shipping) |
| `CreditMemo` | Credit memo |

### Sales.Shipping
**Purpose:** Sales delivery management.

| Entity | Description |
|---|---|
| `SalesDelivery` / `SalesDeliveryLine` | Delivery/picking |

### Sales.Returns
**Purpose:** Returns and RMAs.

| Entity | Description |
|---|---|
| `RMA` | Return Merchandise Authorization |
| `SalesReturn` / `SalesReturnLine` | Return with disposition (return-to-stock, scrap, return-to-vendor, rework) |

### Sales.Commissions
**Purpose:** Sales commission calculation.

| Entity | Description |
|---|---|
| `CommissionPlan` | Commission structure |
| `CommissionCalculation` | Commission runs |
| `CommissionPayment` | Commission payouts |

---

## ⚙️ Platform (7 Modules) — Cross-Cutting Infrastructure

### Platform.Admin
**Purpose:** System administration, security, and audit.

| Entity | Description |
|---|---|
| `User` | System user |
| `Role` | Security role |
| `UserRole` | User-role assignments |
| `Permission` | Granular permissions |
| `RolePermission` | Role-permission mapping |
| `AuditLog` | System audit trail |

### Platform.Workflow
**Purpose:** Business process workflow engine.

| Entity | Description |
|---|---|
| `WorkflowDefinition` / `WorkflowStep` | Workflow templates (with escalation, timeout) |
| `WorkflowInstance` | Running workflow instances |
| `Approval` | Approval records |

### Platform.DocumentManagement
**Purpose:** Document storage and versioning.

| Entity | Description |
|---|---|
| `Document` / `DocumentVersion` / `DocumentType` | File storage with versioning, entity linking, tags |

### Platform.Reporting
**Purpose:** Reporting and dashboards.

| Entity | Description |
|---|---|
| `Report` / `ReportParameter` | Report definitions |
| `Dashboard` | Dashboard configuration |
| `KpiMetric` | KPI with thresholds |

### Platform.Integration
**Purpose:** External system integration.

| Entity | Description |
|---|---|
| `IntegrationEndpoint` | Integration config (Outbound/Inbound/Bidirectional) |
| `IntegrationLog` | Integration transaction log |
| `Webhook` | Webhook registry |
| `ApiKey` | API key management |

### Platform.Notifications
**Purpose:** Notification delivery across channels.

| Entity | Description |
|---|---|
| `Notification` | Notification record |
| `NotificationTemplate` | Templates (Email/SMS/InApp/Push) |
| `NotificationSubscription` | User subscription preferences |
| `AlertRule` | Alert condition rules |

### Platform.ProjectManagement
**Purpose:** Project tracking.

| Entity | Description |
|---|---|
| `Project` / `ProjectTask` / `ProjectResource` | Projects (Internal/Customer/R&D/Capital/Maintenance types) |

---

## Business Process Coverage

| Process | Modules Involved |
|---|---|
| **Procure-to-Pay** | Purchasing.* → Inventory.Receiving → Finance.AccountsPayable → Finance.Treasury |
| **Order-to-Cash** | Sales.* → Inventory.Shipping → Finance.AccountsReceivable → Finance.Treasury |
| **Record-to-Report** | Finance.ChartOfAccounts → Finance.GeneralLedger → Finance.Controlling → Finance.FinancialReporting → Finance.Budgeting |
| **Plan-to-Produce** | Manufacturing.* → Inventory.* → Quality.* |
| **Hire-to-Retire** | HR.Recruitment → HR.Employees → HR.Payroll → HR.Performance → HR.Training → HR.Benefits |
| **Asset-Lifecycle** | Finance.FixedAssets → Finance.Treasury (leases) → Manufacturing.Maintenance |
| **Tax-Management** | Finance.Taxes (touches AP, AR, GL, Sales, Purchasing) |
| **Multi-Entity** | Finance.Intercompany → Finance.MultiCurrency → Finance.Consolidation |

---

## Module Registration Architecture

Each module exposes two extension methods in its `DependencyInjection.cs`:

```csharp
// DI Registration — called in Program.cs
public static IServiceCollection AddXxxModule(this IServiceCollection services)

// EF Entity Configuration — called in OberstoneDbContext.cs  
public static ModelBuilder AddXxxEntities(this ModelBuilder modelBuilder)
```

All 77 modules are registered in `Program.cs` and `OberstoneDbContext.cs`.

---

## Deep Dive Analyses

### ✅ #1: Finance.Common Approval Workflows vs Platform.Workflow — RESOLVED

**Finding:** The two systems are ~70% overlapping and **should be consolidated into `Platform.Workflow`**.

#### Entity Mapping

| Concept | Finance.Common | Platform.Workflow |
|---|---|---|
| Template definition | `ApprovalWorkflow` | `WorkflowDefinition` |
| Step definition | `ApprovalStep` | `WorkflowStep` |
| Runtime tracking | `ApprovalTask` (per-step-per-approver) | `WorkflowInstance` + `Approval` |

#### Feature Comparison

| Feature | Finance.Common | Platform.Workflow |
|---|---|---|
| Trigger types (OnSubmit, OnStatusChange, OnAmountThreshold, Manual) | ✅ | ❌ |
| Step approver types (Any, All, SpecificUser, Role, Manager) | ✅ | ⚠️ Role only |
| Amount threshold gating per step | ✅ | ❌ |
| Escalation support | ❌ | ✅ `IsEscalationEnabled` + `EscalateToRoleId` |
| Template versioning | ❌ | ✅ `Version` field |
| Decision: ReturnedForRevision | ✅ | ❌ (Approved/Rejected/Delegated) |
| Task lifecycle states | 6 states (Pending→InProgress→Completed/TimedOut/Escalated/Cancelled) | 3 states (Pending→Approved/Rejected/Delegated) |
| Instance-level progress tracking | Via individual task statuses | ✅ `WorkflowInstance.CurrentStep` |
| EF Fluent API configuration | ❌ None (relies on convention) | ✅ Full configurations |
| Timeout tracking | ✅ Per-step `TimeoutHours` + per-task `TimeoutAt` | ✅ Per-step `TimeoutHours` |

#### Dependency Constraint

```
Platform.Workflow.csproj → references → Finance.Common.csproj (for BaseEntity)
```

Platform.Workflow already depends on Finance.Common. The reverse would create a circular dependency, so Finance.Common entities **cannot** reference Platform.Workflow. This means the workflow entities in Finance.Common today are isolated and unreachable from the Platform workflow engine.

#### Recommendation

1. **Merge all workflow entities into `Platform.Workflow`** (the correct home for a cross-cutting concern)
2. **Migrate Finance.Common's richer features** into Platform.Workflow's entities:
   - Add `Trigger` enum (`OnSubmit`, `OnStatusChange`, `OnAmountThreshold`, `Manual`) to `WorkflowDefinition`
   - Add `StepType` enum (`AnyApprover`, `AllApprovers`, `SpecificUser`, `Role`, `Manager`) to `WorkflowStep`
   - Add `AmountThreshold` to `WorkflowStep`
   - Add `ReturnedForRevision` to `ApprovalStatus`
   - Add `AssignedAt`, `CompletedAt`, `TimeoutAt` to `Approval`
3. **Delete** `ApprovalWorkflow`, `ApprovalStep`, `ApprovalTask` from `Finance.Common`
4. **Any module needing approval workflow** (e.g., Purchasing.Requisitions, Finance.AccountsPayable) references `Platform.Workflow` directly

**Result:** Single unified workflow engine with triggers, multi-type approvers, amount thresholds, escalation, versioning, and full lifecycle tracking.

---

### ✅ #2: Finance.ChartOfAccounts vs Finance.GeneralLedger — RESOLVED

**Finding:** Both modules define `JournalEntry`, `JournalEntryLine`, `FiscalYear`, and `FiscalPeriod` — but CoA's versions are **far richer**. GL's are simplified copies that should be **deleted** and GL should use CoA's entities.

#### Dependency Chain

```
Finance.GeneralLedger.csproj → references → Finance.ChartOfAccounts.csproj
Finance.ChartOfAccounts.csproj → references → Finance.Common + Finance.Controlling
```

GL already depends on CoA — so GL **can** use CoA entities without circular dependencies.

#### Unique Entities Per Module

| ChartOfAccounts (18 entities) | GeneralLedger (5 entities) |
|---|---|
| Account, AccountType, AccountGroup, AccountSegment | **AccountBalance** ← unique! |
| FinancialDimension, FinancialDimensionValue | |
| DimensionSet, DimensionSetEntry | |
| NumberSequence | |
| ClosingChecklist, ClosingTask, ClosingChecklistInstance | |
| RecurringJournalTemplate, RecurringJournalTemplateLine | |
| **JournalEntry**, **JournalEntryLine** | **JournalEntry**, **JournalEntryLine** |
| **FiscalYear**, **FiscalPeriod** | **FiscalYear**, **FiscalPeriod** |

#### JournalEntry — Side by Side

| Field | CoA | GL | Action |
|---|---|---|---|
| CompanyId, FiscalPeriodId, EntryNumber, EntryDate, Description, Reference, TotalDebit, TotalCredit, ReversedEntryId, IsReversing | ✅ | ✅ | Same — keep CoA |
| PostingDate | ✅ nullable | ✅ required | Keep CoA + make required |
| SiteId | ✅ | ❌ | CoA wins |
| CurrencyId, ExchangeRate | ✅ (default 1) | ❌ | CoA wins |
| SourceDocumentType, SourceDocumentId | ✅ | ❌ | CoA wins |
| SourceModuleId, SourceModuleType | ❌ | ✅ | **Migrate to CoA** |
| PostedAt, PostedBy | ❌ | ✅ | **Migrate to CoA** |
| Navigation: ReversedEntry, Reversals, Lines | ❌ | ✅ | **Migrate to CoA** |
| EntryType enum values | Manual, Accrual, Recurring, Allocated, Closing | Manual, Accrual, Recurring, Allocated, Reversal, Closing | CoA (add Reversal) |
| Status enum values | Draft, PendingApproval, Approved, Posted | Draft, PendingApproval, Approved, Posted, Reversed | CoA (add Reversed) |

#### JournalEntryLine — Side by Side

| Field | CoA | GL | Action |
|---|---|---|---|
| JournalEntryId, AccountId, LineNumber, Description, DebitAmount, CreditAmount, CostCenterId | ✅ | ✅ | Same — keep CoA |
| CompanyId | ❌ | ✅ | **Migrate to CoA** |
| Reference | ❌ | ✅ | **Migrate to CoA** |
| FunctionalAmount | ✅ | ❌ | CoA wins |
| ProfitCenterId, InternalOrderId | ✅ | ❌ | CoA wins (from Controlling) |
| TaxCodeId, TaxAmount | ✅ | ❌ | CoA wins |
| CustomerId, VendorId, AssetId | ✅ | ❌ | CoA wins (cross-module refs) |
| IsReconciled, ReconciledDate | ✅ | ❌ | CoA wins (full reconciliation tracking) |
| DimensionSetId | ✅ | ❌ | CoA wins (rich DimensionSet vs flat Dimension1/Dimension2) |
| Dimension1Id, Dimension2Id | ❌ | ✅ | Discard — CoA's DimensionSet is superior |

#### FiscalYear — Side by Side

| Field | CoA | GL | Action |
|---|---|---|---|
| CompanyId, Name, StartDate, EndDate | ✅ | ✅ | Same — keep CoA |
| Code | ❌ | ✅ | **Migrate to CoA** |
| NumberOfPeriods | ❌ | ✅ | **Migrate to CoA** |
| IsCurrent | ✅ | ✅ (as IsActive) | Keep IsCurrent |
| ClosingDate, ClosedBy | ✅ | ❌ | CoA wins |
| Status enum | NotStarted→Open→Closing→Closed→Locked (5 states) | Open→Closed (2 states) | CoA wins (full lifecycle) |

#### FiscalPeriod — Side by Side

| Field | CoA | GL | Action |
|---|---|---|---|
| FiscalYearId, PeriodNumber, Name, StartDate, EndDate, IsAdjustmentPeriod | ✅ | ✅ | Same — keep CoA |
| CompanyId | ❌ | ✅ | **Migrate to CoA** |
| ClosingDate | ✅ | ✅ (as ClosedAt) | Standardize: ClosedAt |
| Status enum | NotStarted→Open→SoftClose→Closed→Locked (5 states) | Open→Closed→PermanentlyClosed (3 states) | Merge: CoA's 5 + PermanentlyClosed |

#### Recommendation

1. **Keep all 4 entities in `Finance.ChartOfAccounts`** — they are the richer, more complete definitions
2. **Migrate 7 missing fields** from GL versions into CoA: `SourceModuleId`, `SourceModuleType`, `PostedAt`, `PostedBy`, `Code`, `NumberOfPeriods`, `CompanyId` (on JournalEntryLine and FiscalPeriod)
3. **Merge enum values**: add `Reversal`/`Reversed`/`PermanentlyClosed` where needed
4. **Delete 4 entities** from `Finance.GeneralLedger`: JournalEntry, JournalEntryLine, FiscalYear, FiscalPeriod
5. **Update GL's `AccountBalance`** to reference `Finance.ChartOfAccounts.Entities.FiscalPeriod`
6. **GL module** becomes focused on its true purpose: `AccountBalance` management and GL posting logic (services), while CoA owns the entity definitions

**Result:** Clear separation — CoA owns the structural GL entities (accounts, dimensions, fiscal calendar, journal structure); GL owns the runtime balance aggregation and posting engine. No more duplicate entity definitions.

---

## Review Checklist — Remaining Gaps

The following areas still warrant review:

- [ ] **HR.Users vs Platform.Admin**: Both define `User`/`Role` — duplicate user management.
- [ ] **Inventory.WarehouseManagement vs Inventory.Common**: Both define `Warehouse`/`Zone`/`BinLocation` — potential duplication.
- [ ] **Purchasing.Receiving vs Inventory.Receiving**: Two separate receiving modules — may need clear boundary definition.
- [ ] **Sales.Shipping vs Inventory.Shipping**: Two separate shipping modules — may need boundary clarification.
- [ ] **Finance.CashManagement vs Finance.Treasury**: Overlapping `BankAccount`/`BankTransaction`/`BankReconciliation` entities — consolidation candidate.
- [ ] **Manufacturing.Transactions**: Missing `ProductionOutput`/`ProductionCompletion` entities for finished goods receipt.
- [ ] **Inventory**: Missing `InventoryReservation` / `InventoryAllocation` for soft allocation of stock.
- [ ] **Purchasing**: Missing `SupplierEvaluation`/`SupplierScorecard` for vendor performance management.
- [ ] **Sales**: Missing `SalesForecast`/`DemandPlan` for demand forecasting.
- [ ] **Quality**: Missing `SupplierQuality` / `IncomingInspection` specialization.
- [ ] **Platform**: Missing `DataExport`/`DataImport`, `Scheduler`/`JobQueue`, `TenantConfiguration`, `Localization`/`Translation`.
- [ ] **Finance**: Missing `RevenueRecognition` module for ASC 606 / IFRS 15 compliance.
- [ ] **Manufacturing**: Missing `ProductionCosting` / `JobCosting` module for WIP valuation.
- [ ] **No dedicated Reporting/Analytics data layer** (e.g., star schema, cubes, or data warehouse integration).
- [ ] **No EDI/eCommerce module** for electronic document exchange (850, 810, 856, etc.).
- [ ] **No MasterDataManagement (MDM)** module for cross-module data governance.

---

## Module Count Summary

| Domain | Count |
|---|---|
| Finance | 14 |
| HR | 10 |
| Inventory | 11 |
| Manufacturing | 11 |
| Purchasing | 9 |
| Quality | 6 |
| Sales | 9 |
| Platform | 7 |
| **Total** | **77** |

## Entity Count Summary

| Domain | Approximate Entities |
|---|---|
| Finance | ~90 |
| HR | ~25 |
| Inventory | ~35 |
| Manufacturing | ~35 |
| Purchasing | ~20 |
| Quality | ~15 |
| Sales | ~20 |
| Platform | ~25 |
| **Total** | **~265** |
