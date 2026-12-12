using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>
/// Fixed, reviewed SQL Server compatibility policy. Call only in the SQL Server
/// provider branch after every owning-module mapping. Never discovers new cuts.
/// </summary>
public static class SqlServerCascadeCompatibility
{
    public sealed record Entry(string DependentClrType, string PrincipalClrType, string PropertyName,
        DeleteBehavior ExpectedOriginal, string Reason)
    {
        public DeleteBehavior Replacement => ExpectedOriginal switch
        {
            DeleteBehavior.Cascade => DeleteBehavior.ClientCascade,
            DeleteBehavior.SetNull => DeleteBehavior.ClientSetNull,
            _ => throw new InvalidOperationException("Only reviewed Cascade/SetNull actions are allowed.")
        };
    }

    // Offline full-model analysis: 444 original database-cascade edges. Each
    // selected edge is necessary when restored individually (inclusion-minimal,
    // not a globally minimum cut). No FK/table/property/index is removed.
    public static IReadOnlyList<Entry> Entries { get; } = Array.AsReadOnly(new Entry[]
    {
        new("OberstoneERP.Modules.Finance.AccountsPayable.Entities.ExpenseClaimLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ExpenseClaimLine"),
        new("OberstoneERP.Modules.Finance.AccountsPayable.Entities.VendorDebitNoteLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> VendorDebitNoteLine"),
        new("OberstoneERP.Modules.Finance.AccountsPayable.Entities.VendorInvoiceLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> VendorInvoiceLine"),
        new("OberstoneERP.Modules.Finance.AccountsPayable.Entities.VendorPaymentAllocation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> VendorPaymentAllocation"),
        new("OberstoneERP.Modules.Finance.AccountsPayable.Entities.VendorReturnLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> VendorReturnLine"),
        new("OberstoneERP.Modules.Finance.AccountsReceivable.Entities.CustomerCreditNoteLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CustomerCreditNoteLine"),
        new("OberstoneERP.Modules.Finance.AccountsReceivable.Entities.CustomerInvoiceLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CustomerInvoiceLine"),
        new("OberstoneERP.Modules.Finance.AccountsReceivable.Entities.CustomerPaymentAllocation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CustomerPaymentAllocation"),
        new("OberstoneERP.Modules.Finance.AccountsReceivable.Entities.DunningRunLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DunningRunLine"),
        new("OberstoneERP.Modules.Finance.Budgeting.Entities.Budget", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Budget"),
        new("OberstoneERP.Modules.Finance.Budgeting.Entities.BudgetLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BudgetLine"),
        new("OberstoneERP.Modules.Finance.Budgeting.Entities.BudgetScenarioLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BudgetScenarioLine"),
        new("OberstoneERP.Modules.Finance.CashManagement.Entities.BankReconciliation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BankReconciliation"),
        new("OberstoneERP.Modules.Finance.CashManagement.Entities.BankTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BankTransaction"),
        new("OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.ClosingTask", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ClosingTask"),
        new("OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.DimensionSetEntry", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DimensionSetEntry"),
        new("OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.FinancialDimensionValue", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> FinancialDimensionValue"),
        new("OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.FiscalPeriod", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> FiscalPeriod"),
        new("OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.JournalEntryLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> JournalEntryLine"),
        new("OberstoneERP.Modules.Finance.Common.Entities.DocumentNote", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DocumentNote"),
        new("OberstoneERP.Modules.Finance.Common.Entities.DocumentTag", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DocumentTag"),
        new("OberstoneERP.Modules.Finance.Common.Entities.DocumentTagAssignment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DocumentTagAssignment"),
        new("OberstoneERP.Modules.Finance.Common.Entities.FinancialReportDefinition", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> FinancialReportDefinition"),
        new("OberstoneERP.Modules.Finance.Common.Entities.NotificationTemplate", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> NotificationTemplate"),
        new("OberstoneERP.Modules.Finance.Common.Entities.Site", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Site"),
        new("OberstoneERP.Modules.Finance.FinancialReporting.Entities.ReportLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ReportLine"),
        new("OberstoneERP.Modules.Finance.FixedAssets.Entities.AssetDepreciation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> AssetDepreciation"),
        new("OberstoneERP.Modules.Finance.FixedAssets.Entities.AssetLeaseScheduleLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> AssetLeaseScheduleLine"),
        new("OberstoneERP.Modules.Finance.FixedAssets.Entities.AssetSplitLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> AssetSplitLine"),
        new("OberstoneERP.Modules.Finance.FixedAssets.Entities.CIPCostEntry", "OberstoneERP.Modules.Finance.Common.Entities.Currency", "CurrencyId", DeleteBehavior.Cascade, "duplicate: Tenant -> CIPCostEntry"),
        new("OberstoneERP.Modules.Finance.FixedAssets.Entities.CIPCostEntry", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CIPCostEntry"),
        new("OberstoneERP.Modules.Finance.Intercompany.Entities.ConsolidationEntry", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ConsolidationEntry"),
        new("OberstoneERP.Modules.Finance.Intercompany.Entities.ConsolidationGroupCompany", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ConsolidationGroupCompany"),
        new("OberstoneERP.Modules.Finance.Intercompany.Entities.ConsolidationRule", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ConsolidationRule"),
        new("OberstoneERP.Modules.Finance.Intercompany.Entities.IntercompanyTransactionLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> IntercompanyTransactionLine"),
        new("OberstoneERP.Modules.Finance.MultiCurrency.Entities.RevaluationLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> RevaluationLine"),
        new("OberstoneERP.Modules.Finance.Taxes.Entities.TaxGroupLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TaxGroupLine"),
        new("OberstoneERP.Modules.Finance.Taxes.Entities.TaxRate", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TaxRate"),
        new("OberstoneERP.Modules.Finance.Taxes.Entities.TaxReportBox", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TaxReportBox"),
        new("OberstoneERP.Modules.Finance.Taxes.Entities.TaxRule", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TaxRule"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.BankDepositLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BankDepositLine"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.BankStatementLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BankStatementLine"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.CashPoolingAccount", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CashPoolingAccount"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.InvestmentTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Company", "CompanyId", DeleteBehavior.Cascade, "duplicate: Tenant -> InvestmentTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.InvestmentTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> InvestmentTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.Loan", "OberstoneERP.Modules.Finance.ChartOfAccounts.Entities.Account", "LoanPayableAccountId", DeleteBehavior.Cascade, "duplicate: Tenant -> LoanTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.LoanCovenant", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> LoanCovenant"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.LoanScheduleLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> LoanScheduleLine"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.LoanTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Company", "CompanyId", DeleteBehavior.Cascade, "duplicate: Tenant -> LoanTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.LoanTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> LoanTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.PettyCashAccount", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PettyCashAccount"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.PettyCashTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PettyCashTransaction"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.TreasuryPosition", "OberstoneERP.Modules.Finance.Treasury.Entities.BankAccount", "BankAccountId", DeleteBehavior.Cascade, "duplicate: Tenant -> TreasuryPosition"),
        new("OberstoneERP.Modules.Finance.Treasury.Entities.TreasuryPosition", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TreasuryPosition"),
        new("OberstoneERP.Modules.HR.Benefits.Entities.BenefitClaim", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BenefitClaim"),
        new("OberstoneERP.Modules.HR.Benefits.Entities.BenefitEnrollment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BenefitEnrollment"),
        new("OberstoneERP.Modules.HR.Employees.Entities.DepartmentCostCenterAssignment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DepartmentCostCenterAssignment"),
        new("OberstoneERP.Modules.HR.Employees.Entities.EmployeeCostCenterAssignment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> EmployeeCostCenterAssignment"),
        new("OberstoneERP.Modules.HR.Organization.Entities.Position", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Position"),
        new("OberstoneERP.Modules.HR.Payroll.Entities.PaySlip", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PaySlip"),
        new("OberstoneERP.Modules.HR.Payroll.Entities.PayrollLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PayrollLine"),
        new("OberstoneERP.Modules.HR.Performance.Entities.Goal", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Goal"),
        new("OberstoneERP.Modules.HR.Recruitment.Entities.Interview", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Interview"),
        new("OberstoneERP.Modules.HR.Recruitment.Entities.JobApplication", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> JobApplication"),
        new("OberstoneERP.Modules.HR.Recruitment.Entities.OfferLetter", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> OfferLetter"),
        new("OberstoneERP.Modules.HR.Training.Entities.TrainingEnrollment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TrainingEnrollment"),
        new("OberstoneERP.Modules.HR.Training.Entities.TrainingSession", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TrainingSession"),
        new("OberstoneERP.Modules.HR.Users.Entities.UserRoleAssignment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> UserRoleAssignment"),
        new("OberstoneERP.Modules.Inventory.Items.Entities.Item", "OberstoneERP.Modules.Inventory.Items.Entities.ItemRevision", "CurrentRevisionId", DeleteBehavior.SetNull, "cycle: Item -> Item"),
        new("OberstoneERP.Modules.Inventory.LotSerial.Entities.ItemLotTemplate", "OberstoneERP.Modules.Inventory.LotSerial.Entities.GlobalLotSequence", "GlobalLotSequenceId", DeleteBehavior.SetNull, "duplicate: GlobalLotSequence -> LotNumber"),
        new("OberstoneERP.Modules.Inventory.LotSerial.Entities.SerialNumber", "OberstoneERP.Modules.Inventory.LotSerial.Entities.SerialNumber", "ParentSerialId", DeleteBehavior.SetNull, "cycle: GlobalLotSequence -> SerialNumber"),
        new("OberstoneERP.Modules.Inventory.PhysicalCount.Entities.PhysicalCountLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PhysicalCountLine"),
        new("OberstoneERP.Modules.Inventory.Receiving.Entities.GoodsReceiptLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> GoodsReceiptLine"),
        new("OberstoneERP.Modules.Inventory.Shipping.Entities.ShipmentLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ShipmentLine"),
        new("OberstoneERP.Modules.Inventory.Transfers.Entities.StockTransferLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> StockTransferLine"),
        new("OberstoneERP.Modules.Inventory.WarehouseManagement.Entities.BinLocation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> BinLocation"),
        new("OberstoneERP.Modules.Inventory.WarehouseManagement.Entities.BinLocation", "OberstoneERP.Modules.Inventory.WarehouseManagement.Entities.WarehouseZone", "ZoneId", DeleteBehavior.SetNull, "duplicate: InventoryWarehouseManagementWarehouses -> BinLocation"),
        new("OberstoneERP.Modules.Inventory.WarehouseManagement.Entities.WarehouseZone", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> WarehouseZone"),
        new("OberstoneERP.Modules.Manufacturing.Common.Entities.Resource", "OberstoneERP.Modules.Manufacturing.Common.Entities.ResourceGroup", "PrimaryResourceGroupId", DeleteBehavior.SetNull, "duplicate: ResourceGroup -> ResourceGroupAssignment"),
        new("OberstoneERP.Modules.Manufacturing.Engineering.Entities.ECOLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ECOLine"),
        new("OberstoneERP.Modules.Manufacturing.MRP.Entities.MRPActionMessage", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> MRPActionMessage"),
        new("OberstoneERP.Modules.Manufacturing.MRP.Entities.MRPPlanDetail", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> MRPPlanDetail"),
        new("OberstoneERP.Modules.Manufacturing.Maintenance.Entities.MaintenanceWorkOrder", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> MaintenanceWorkOrder"),
        new("OberstoneERP.Modules.Manufacturing.Scheduling.Entities.ScheduleLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ScheduleLine"),
        new("OberstoneERP.Modules.Manufacturing.Transactions.Entities.LaborTransaction", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> LaborTransaction"),
        new("OberstoneERP.Modules.Manufacturing.Transactions.Entities.MaterialIssueLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> MaterialIssueLine"),
        new("OberstoneERP.Modules.Manufacturing.Transactions.Entities.TimeAndExpenseEntry", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> TimeAndExpenseEntry"),
        new("OberstoneERP.Modules.Manufacturing.Transactions.Entities.WorkOrderProgress", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> WorkOrderProgress"),
        new("OberstoneERP.Modules.Manufacturing.WorkOrders.Entities.ProductionScheduleEntry", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ProductionScheduleEntry"),
        new("OberstoneERP.Modules.Manufacturing.WorkOrders.Entities.ProductionScheduleEntry", "OberstoneERP.Modules.Manufacturing.WorkOrders.Entities.WorkOrderOperation", "WorkOrderOperationId", DeleteBehavior.SetNull, "duplicate: Tenant -> ProductionScheduleEntry"),
        new("OberstoneERP.Modules.Manufacturing.WorkOrders.Entities.WorkOrderComponent", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> WorkOrderComponent"),
        new("OberstoneERP.Modules.Manufacturing.WorkOrders.Entities.WorkOrderOperation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> WorkOrderOperation"),
        new("OberstoneERP.Modules.Platform.Admin.Entities.RolePermission", "OberstoneERP.Modules.Platform.Admin.Entities.Role", "RoleId", DeleteBehavior.Cascade, "duplicate: Tenant -> RolePermission"),
        new("OberstoneERP.Modules.Platform.Admin.Entities.RolePermission", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> RolePermission"),
        new("OberstoneERP.Modules.Platform.Admin.Entities.UserRole", "OberstoneERP.Modules.Platform.Admin.Entities.Role", "RoleId", DeleteBehavior.Cascade, "duplicate: Tenant -> UserRole"),
        new("OberstoneERP.Modules.Platform.Admin.Entities.UserRole", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> UserRole"),
        new("OberstoneERP.Modules.Platform.DocumentManagement.Entities.DocumentVersion", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DocumentVersion"),
        new("OberstoneERP.Modules.Platform.Integration.Entities.IntegrationLog", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> IntegrationLog"),
        new("OberstoneERP.Modules.Platform.ProjectManagement.Entities.ProjectResource", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ProjectResource"),
        new("OberstoneERP.Modules.Platform.ProjectManagement.Entities.ProjectTask", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ProjectTask"),
        new("OberstoneERP.Modules.Platform.Reporting.Entities.ReportParameter", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ReportParameter"),
        new("OberstoneERP.Modules.Platform.Workflow.Entities.Approval", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> Approval"),
        new("OberstoneERP.Modules.Platform.Workflow.Entities.WorkflowStep", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> WorkflowStep"),
        new("OberstoneERP.Modules.Purchasing.Contracts.Entities.ContractLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ContractLine"),
        new("OberstoneERP.Modules.Purchasing.Contracts.Entities.ContractRelease", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ContractRelease"),
        new("OberstoneERP.Modules.Purchasing.Receiving.Entities.PurchaseReceiptLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> PurchasingReceivingReceiptLines"),
        new("OberstoneERP.Modules.Purchasing.Requisitions.Entities.RequisitionApproval", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> RequisitionApproval"),
        new("OberstoneERP.Modules.Purchasing.Requisitions.Entities.RequisitionLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> RequisitionLine"),
        new("OberstoneERP.Modules.Quality.CAPA.Entities.CAPAInvestigation", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CAPAInvestigation"),
        new("OberstoneERP.Modules.Quality.Calibration.Entities.CalibrationRecord", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> CalibrationRecord"),
        new("OberstoneERP.Modules.Quality.Common.Entities.QualityInspectionPlanTest", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> QualityInspectionPlanTest"),
        new("OberstoneERP.Modules.Quality.Common.Entities.QualityTestOption", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> QualityTestOption"),
        new("OberstoneERP.Modules.Quality.ControlPlans.Entities.ControlPlanCharacteristic", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ControlPlanCharacteristic"),
        new("OberstoneERP.Modules.Quality.Inspections.Entities.QualityInspectionPlanAssignment", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> QualityInspectionPlanAssignment"),
        new("OberstoneERP.Modules.Quality.Inspections.Entities.QualityInspectionResult", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> QualityInspectionResult"),
        new("OberstoneERP.Modules.Quality.NonConformance.Entities.NonConformance", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> NonConformance"),
        new("OberstoneERP.Modules.Quality.NonConformance.Entities.NonConformanceDisposition", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> NonConformanceDisposition"),
        new("OberstoneERP.Modules.Sales.Invoicing.Entities.InvoiceLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> InvoiceLine"),
        new("OberstoneERP.Modules.Sales.Returns.Entities.ReturnLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> ReturnLine"),
        new("OberstoneERP.Modules.Sales.Returns.Entities.SalesReturn", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> SalesReturn"),
        new("OberstoneERP.Modules.Sales.Shipping.Entities.DeliveryLine", "OberstoneERP.Modules.Finance.Common.Entities.Tenant", "TenantId", DeleteBehavior.Cascade, "duplicate: Tenant -> DeliveryLine"),
    });

    public static ModelBuilder ApplySqlServerCascadeCompatibility(this ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var all = builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        // Resolve and validate the WHOLE manifest before changing any mapping.
        // Unexpected owner/schema drift fails rather than adding runtime cuts.
        var matched = new List<(IMutableForeignKey ForeignKey, Entry Policy)>();
        foreach (var entry in Entries)
        {
            var matches = all.Where(fk => Matches(fk, entry)).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"SQL Server cascade policy expected exactly one FK for {entry}; found {matches.Length}.");
            if (matches[0].DeleteBehavior != entry.ExpectedOriginal)
                throw new InvalidOperationException($"SQL Server cascade policy expected {entry.ExpectedOriginal} for {entry}; found {matches[0].DeleteBehavior}.");
            matched.Add((matches[0], entry));
        }
        foreach (var (fk, policy) in matched) fk.DeleteBehavior = policy.Replacement;
        AssertNoDatabaseCascadeConflicts(builder.Model);
        return builder;
    }

    public static bool Matches(IReadOnlyForeignKey foreignKey, Entry entry)
        => foreignKey.DeclaringEntityType.ClrType.FullName == entry.DependentClrType
            && foreignKey.PrincipalEntityType.ClrType.FullName == entry.PrincipalClrType
            && foreignKey.Properties.Count == 1 && foreignKey.Properties[0].Name == entry.PropertyName;

    /// <summary>Reject new physical cascade cycles/diamonds; does not modify the model.</summary>
    public static void AssertNoDatabaseCascadeConflicts(IReadOnlyModel model)
    {
        var edges = model.GetEntityTypes().SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull)
            .Where(fk => fk.DeclaringEntityType.GetTableName() != null && fk.PrincipalEntityType.GetTableName() != null)
            .Select(fk => (Principal: Table(fk.PrincipalEntityType), Dependent: Table(fk.DeclaringEntityType),
                Label: $"{fk.DeclaringEntityType.ClrType.FullName}.{string.Join(",", fk.Properties.Select(p => p.Name))}"))
            .Distinct().ToArray();
        var nodes = edges.SelectMany(e => new[] { e.Principal, e.Dependent }).Distinct().ToArray();
        var outgoing = edges.GroupBy(e => e.Principal).ToDictionary(g => g.Key, g => g.ToArray());
        var indegree = nodes.ToDictionary(n => n, n => edges.Count(e => e.Dependent == n));
        var ready = new Queue<string>(nodes.Where(n => indegree[n] == 0));
        var order = new List<string>();
        while (ready.TryDequeue(out var node))
        {
            order.Add(node);
            if (!outgoing.TryGetValue(node, out var children)) continue;
            foreach (var edge in children) if (--indegree[edge.Dependent] == 0) ready.Enqueue(edge.Dependent);
        }
        if (order.Count != nodes.Length)
            throw new InvalidOperationException("Unreviewed SQL Server database cascade cycle: " +
                string.Join(", ", nodes.Where(n => indegree[n] > 0)));
        // On the DAG, path multiplicities saturate at two; O(V*(V+E)), no
        // exponential path enumeration or silent diagnostic truncation.
        foreach (var root in nodes)
        {
            var paths = nodes.ToDictionary(n => n, _ => 0);
            paths[root] = 1;
            foreach (var node in order)
            {
                if (paths[node] == 0 || !outgoing.TryGetValue(node, out var children)) continue;
                foreach (var edge in children)
                {
                    paths[edge.Dependent] = Math.Min(2, paths[edge.Dependent] + paths[node]);
                    if (paths[edge.Dependent] > 1)
                        throw new InvalidOperationException($"Unreviewed SQL Server database cascade paths: {root} -> {edge.Dependent}, via {edge.Label}.");
                }
            }
        }
    }

    private static string Table(IReadOnlyEntityType entity)
        => $"{entity.GetSchema() ?? "dbo"}.{entity.GetTableName()}";
}
