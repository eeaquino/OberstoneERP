using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common;
using OberstoneERP.Modules.Finance.Common.ValueGeneration;
using OberstoneERP.Modules.Finance.ChartOfAccounts;
using OberstoneERP.Modules.Finance.AccountsPayable;
using OberstoneERP.Modules.Finance.AccountsReceivable;
using OberstoneERP.Modules.Finance.Budgeting;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.FixedAssets;
using OberstoneERP.Modules.Finance.Intercompany;
using OberstoneERP.Modules.Finance.Taxes;
using OberstoneERP.Modules.Finance.Treasury;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.LotSerial;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.CycleCount;
using OberstoneERP.Modules.Inventory.Replenishment;
using OberstoneERP.Modules.HR.Common;
using OberstoneERP.Modules.HR.Employees;
using OberstoneERP.Modules.HR.Users;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.WorkOrders;
using OberstoneERP.Modules.Manufacturing.MRP;
using OberstoneERP.Modules.Manufacturing.Transactions;
using OberstoneERP.Modules.Quality.Common;
using OberstoneERP.Modules.Quality.Inspections;
using OberstoneERP.Modules.Quality.NonConformance;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Vendors;
using OberstoneERP.Modules.Purchasing.PurchaseOrders;
using OberstoneERP.Modules.Purchasing.PurchaseQuotes;
using OberstoneERP.Modules.Purchasing.ApprovedVendorItems;
using OberstoneERP.Modules.Purchasing.PriceLists;
using OberstoneERP.Modules.Sales.Common;
using OberstoneERP.Modules.Sales.CRM;
using OberstoneERP.Modules.Sales.PriceLists;
using OberstoneERP.Modules.Sales.Quotes;
using OberstoneERP.Modules.Sales.Orders;
using OberstoneERP.Modules.Finance.GeneralLedger;
using OberstoneERP.Modules.Finance.CashManagement;
using OberstoneERP.Modules.Finance.FinancialReporting;
using OberstoneERP.Modules.Finance.MultiCurrency;
using OberstoneERP.Modules.HR.Payroll;
using OberstoneERP.Modules.HR.Benefits;
using OberstoneERP.Modules.HR.TimeAndAttendance;
using OberstoneERP.Modules.HR.Recruitment;
using OberstoneERP.Modules.HR.Performance;
using OberstoneERP.Modules.HR.Training;
using OberstoneERP.Modules.HR.Organization;
using OberstoneERP.Modules.Inventory.WarehouseManagement;
using OberstoneERP.Modules.Inventory.Receiving;
using OberstoneERP.Modules.Inventory.Shipping;
using OberstoneERP.Modules.Inventory.Transfers;
using OberstoneERP.Modules.Inventory.PhysicalCount;
using OberstoneERP.Modules.Manufacturing.Engineering;
using OberstoneERP.Modules.Manufacturing.CapacityPlanning;
using OberstoneERP.Modules.Manufacturing.Scheduling;
using OberstoneERP.Modules.Manufacturing.Maintenance;
using OberstoneERP.Modules.Purchasing.Requisitions;
using OberstoneERP.Modules.Purchasing.Receiving;
using OberstoneERP.Modules.Purchasing.Contracts;
using OberstoneERP.Modules.Quality.CAPA;
using OberstoneERP.Modules.Quality.ControlPlans;
using OberstoneERP.Modules.Quality.Calibration;
using OberstoneERP.Modules.Sales.Shipping;
using OberstoneERP.Modules.Sales.Returns;
using OberstoneERP.Modules.Sales.Invoicing;
using OberstoneERP.Modules.Sales.Commissions;
using OberstoneERP.Modules.Platform.ProjectManagement;
using OberstoneERP.Modules.Platform.Workflow;
using OberstoneERP.Modules.Platform.DocumentManagement;
using OberstoneERP.Modules.Platform.Reporting;
using OberstoneERP.Modules.Platform.Admin;
using OberstoneERP.Modules.Platform.Integration;
using OberstoneERP.Modules.Platform.Notifications;

namespace OberstoneERP;

/// <summary>
/// Central database context for OberstoneERP.
/// All entity configurations are discovered from module assemblies via the ModelBuilder extensions.
/// </summary>
public class OberstoneDbContext : DbContext
{
    public OberstoneDbContext(DbContextOptions<OberstoneDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Applies pre-convention defaults before model building begins.
    /// When <see cref="EntityGuidConfiguration.ColumnType"/> is set (non-native UUID databases
    /// like MySQL, SQLite, Oracle), ALL Guid properties — primary keys AND foreign keys —
    /// receive the configured column type so joins work correctly.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Derive storage from this context's provider, not mutable process-global state.
        var provider = Database.ProviderName ?? "";
        if (provider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            configurationBuilder.Properties<Guid>().HaveColumnType("TEXT");
            configurationBuilder.Properties<DateTimeOffset>()
                .HaveConversion<Microsoft.EntityFrameworkCore.Storage.ValueConversion.DateTimeOffsetToBinaryConverter>();
        }
        else if (provider.Contains("MySql", StringComparison.OrdinalIgnoreCase))
            configurationBuilder.Properties<Guid>().HaveColumnType("char(36)");
        else if (!provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) && !provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            configurationBuilder.ApplyGuidStorageConvention();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Outbox, immutable event log, sequence head, and per-module replay watermarks.
        modelBuilder.ApplyErpMessagingSchema();

        // ---- Modules register their entity configurations here ----
        modelBuilder
            .AddCommonEntities()
            .AddChartOfAccountsEntities()
            .AddAccountsPayableEntities()
            .AddAccountsReceivableEntities()
            .AddBudgetingEntities()
            .AddControllingEntities()
            .AddFixedAssetsEntities()
            .AddIntercompanyEntities()
            .AddTaxesEntities()
            .AddTreasuryEntities()
            // Inventory modules
            .AddInventoryCommonEntities()
            .AddInventoryItemsEntities()
            .AddInventoryLotSerialEntities()
            .AddInventoryCostingEntities()
            .AddInventoryCycleCountEntities()
            .AddInventoryReplenishmentEntities()
            // HR modules
            .AddHRCommonEntities()
            .AddHREmployeesEntities()
            .AddHRUsersEntities()
            // Manufacturing modules
            .AddManufacturingCommonEntities()
            .AddBillOfMaterialsEntities()
            .AddRoutingEntities()
            .AddWorkOrdersEntities()
            .AddMRPEntities()
            .AddManufacturingTransactionsEntities()
            // Quality modules
            .AddQualityCommonEntities()
            .AddQualityInspectionsEntities()
            .AddQualityNonConformanceEntities()
            // Purchasing modules
            .AddPurchasingCommonEntities()
            .AddPurchasingVendorsEntities()
            .AddPurchaseOrdersEntities()
            .AddPurchaseQuotesEntities()
            .AddApprovedVendorItemsEntities()
            .AddPriceListsEntities()
            // Sales modules
            .AddSalesCommonEntities()
            .AddSalesCRMEntities()
            .AddSalesPriceListsEntities()
            .AddSalesQuotesEntities()
            .AddSalesOrdersEntities()
            // Finance modules
            .AddGeneralLedgerEntities()
            .AddCashManagementEntities()
            .AddFinancialReportingEntities()
            .AddMultiCurrencyEntities()
            // HR modules
            .AddPayrollEntities()
            .AddBenefitsEntities()
            .AddTimeAndAttendanceEntities()
            .AddRecruitmentEntities()
            .AddPerformanceEntities()
            .AddTrainingEntities()
            .AddOrganizationEntities()
            // Inventory modules
            .AddWarehouseManagementEntities()
            .AddInventoryReceivingEntities()
            .AddInventoryShippingEntities()
            .AddTransfersEntities()
            .AddPhysicalCountEntities()
            // Manufacturing modules
            .AddEngineeringEntities()
            .AddCapacityPlanningEntities()
            .AddSchedulingEntities()
            .AddMaintenanceEntities()
            // Purchasing modules
            .AddRequisitionsEntities()
            .AddPurchasingReceivingEntities()
            .AddContractsEntities()
            // Quality modules
            .AddCAPAEntities()
            .AddControlPlansEntities()
            .AddCalibrationEntities()
            // Sales modules
            .AddSalesShippingEntities()
            .AddReturnsEntities()
            .AddInvoicingEntities()
            .AddCommissionsEntities()
            // Platform modules
            .AddProjectManagementEntities()
            .AddWorkflowEntities()
            .AddDocumentManagementEntities()
            .AddReportingEntities()
            .AddAdminEntities()
            .AddIntegrationEntities()
            .AddNotificationsEntities();
        // Owner-specific setup projections and boundary overrides are applied after legacy mappings.
        OberstoneERP.Infrastructure.Setup.SetupComposition.AddSetupModuleEntities(modelBuilder);
        // ----------------------------------------------------------
        modelBuilder.Entity<OberstoneERP.Infrastructure.Setup.SetupEventReceipt>(receipt =>
        {
            receipt.ToTable("__Setup_EventReceipts");
            receipt.HasKey(x => new { x.Consumer, x.Effect, x.EventId });
            receipt.Property(x => x.Consumer).HasMaxLength(100);
            receipt.Property(x => x.Effect).HasMaxLength(64);
            receipt.Property(x => x.PayloadHash).HasMaxLength(64);
        });
        modelBuilder.Entity<OberstoneERP.Infrastructure.Setup.SetupRequestReceipt>(receipt =>
        {
            receipt.ToTable("__Setup_RequestReceipts");
            receipt.HasKey(x => new { x.TenantId, x.CompanyId, x.UserId, x.RouteHash, x.KeyHash });
            receipt.Property(x => x.RouteHash).HasMaxLength(64);
            receipt.Property(x => x.KeyHash).HasMaxLength(64);
            receipt.Property(x => x.RequestHash).HasMaxLength(64);
            receipt.Property(x => x.ContentType).HasMaxLength(100);
            receipt.Property(x => x.Etag).HasMaxLength(100);
            receipt.Property(x => x.Location).HasMaxLength(500);
        });
        OberstoneERP.Infrastructure.Setup.MessagingOperationsModel.AddMessagingOperationsModel(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionRebuildRegistration.AddProjectionRebuildModel(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionEpochModel.AddProjectionEpochRuntimeEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.FrozenExportModel.AddFrozenExportEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionReplayModel.AddProjectionReplayEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionFenceDrainModel.AddProjectionFenceDrainEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionRebuildBridgeModel.AddProjectionRebuildBridgeEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionDatasetModel.AddProjectionDatasetEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.SourceOnlyPublicationModel.AddSourceOnlyPublicationEntities(modelBuilder);
        OberstoneERP.Infrastructure.Setup.ProjectionRebuildFinalizationModel.AddProjectionRebuildFinalizationEntities(modelBuilder);
        // utf8mb4 varchar(8000) payload pairs exceed MySQL's 65,535-byte row limit.
        // Keep validation lengths and other providers unchanged; unindexed large bodies belong off-row.
        if ((Database.ProviderName ?? "").Contains("MySql", StringComparison.OrdinalIgnoreCase))
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                .Where(p => p.ClrType == typeof(string) && p.GetMaxLength() >= 4000 && !p.GetContainingIndexes().Any()))
                property.SetColumnType("longtext");
        // Preserve all legacy FK/scalar/index shapes while replacing only the reviewed SQL Server
        // physical cascade conflicts; tracked loaded dependents retain client cascade/null behavior.
        if (Database.IsSqlServer())
            OberstoneERP.Infrastructure.Setup.SqlServerCascadeCompatibility.ApplySqlServerCascadeCompatibility(modelBuilder);
    }
}
