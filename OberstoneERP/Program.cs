using Anoi.ModuleMessenger.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;
using OberstoneERP.Data;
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

var builder = WebApplication.CreateBuilder(args);
// Console logging needs no machine-level EventLog privileges. Windows EventLog is deployment opt-in.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
if (OperatingSystem.IsWindows() && builder.Configuration.GetValue<bool>("Logging:WindowsEventLog:Enabled"))
    builder.Logging.AddEventLog(options =>
    {
        if (OperatingSystem.IsWindows()) options.SourceName = builder.Configuration["Logging:WindowsEventLog:SourceName"] ?? "OberstoneERP";
    });

// ────────────────────────────────────────────────────────────────────
//  Database provider — pick ONE.
//
//  First-class providers (auto-configure GUID column storage):
//    UseOberstoneSqlServer    → uniqueidentifier (native UUID)
//    UseOberstonePostgreSql    → uuid             (native UUID)
//    UseOberstoneMySql         → char(36)
//
//  Any other database (SQLite, Oracle, Cosmos DB, etc.):
//    Add the EF Core NuGet package, call the standard UseXxx method,
//    then chain .ConfigureGuidStorage("...") or read from config:
//
//      .ConfigureGuidStorageFromConfiguration(builder.Configuration)
//
//    Set the column type in appsettings.json:
//      "Database": { "GuidColumnType": "TEXT" }
// ────────────────────────────────────────────────────────────────────

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<OberstoneDbContext>(options =>
{
    // ── Uncomment your provider ────────────────────────────────────

    // Configuration selects one provider; no migrations are applied at startup.
    var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
    switch (provider.ToLowerInvariant())
    {
        case "sqlserver": options.UseOberstoneSqlServer(connectionString); break;
        case "postgresql": options.UseOberstonePostgreSql(connectionString); break;
        case "mysql": options.UseOberstoneMySql(connectionString,
            new MySqlServerVersion(new Version(builder.Configuration["Database:ServerVersion"] ?? "8.0.36"))); break;
        case "sqlite": options.UseSqlite(connectionString).ConfigureGuidStorage("TEXT"); break;
        default: throw new InvalidOperationException($"Unsupported setup database provider '{provider}'.");
    }

    // PostgreSQL
    // options.UseOberstonePostgreSql(connectionString);

    // MySQL / MariaDB
    // options.UseOberstoneMySql(connectionString);

    // ── Custom / other databases ───────────────────────────────────
    // options.UseSqlite(connectionString)
    //        .ConfigureGuidStorage("TEXT");
    //
    // Or read from appsettings.json:
    // options.UseSqlite(connectionString)
    //        .ConfigureGuidStorageFromConfiguration(builder.Configuration);
});

// ── Modules ────────────────────────────────────────────────────────
builder.Services
    .AddCommonModule()
    .AddChartOfAccountsModule()
    .AddAccountsPayableModule()
    .AddAccountsReceivableModule()
    .AddBudgetingModule()
    .AddControllingModule()
    .AddFixedAssetsModule()
    .AddIntercompanyModule()
    .AddTaxesModule()
    .AddTreasuryModule()
    // Inventory modules
    .AddInventoryCommonModule()
    .AddInventoryItemsModule()
    .AddInventoryLotSerialModule()
    .AddInventoryCostingModule()
    .AddInventoryCycleCountModule()
    .AddInventoryReplenishmentModule()
    // HR modules
    .AddHRCommonModule()
    .AddHREmployeesModule()
    .AddHRUsersModule()
    // Manufacturing modules
    .AddManufacturingCommonModule()
    .AddBillOfMaterialsModule()
    .AddRoutingModule()
    .AddWorkOrdersModule()
    .AddMRPModule()
    .AddManufacturingTransactionsModule()
    // Quality modules
    .AddQualityCommonModule()
    .AddQualityInspectionsModule()
    .AddQualityNonConformanceModule()
    // Purchasing modules
    .AddPurchasingCommonModule()
    .AddPurchasingVendorsModule()
    .AddPurchaseOrdersModule()
    .AddPurchaseQuotesModule()
    .AddApprovedVendorItemsModule()
    .AddPriceListsModule()
    // Sales modules
    .AddSalesCommonModule()
    .AddSalesCRMModule()
    .AddSalesPriceListsModule()
    .AddSalesQuotesModule()
    .AddSalesOrdersModule()
    // Finance modules
    .AddGeneralLedgerModule()
    .AddCashManagementModule()
    .AddFinancialReportingModule()
    .AddMultiCurrencyModule()
    // HR modules
    .AddPayrollModule()
    .AddBenefitsModule()
    .AddTimeAndAttendanceModule()
    .AddRecruitmentModule()
    .AddPerformanceModule()
    .AddTrainingModule()
    .AddOrganizationModule()
    // Inventory modules
    .AddWarehouseManagementModule()
    .AddInventoryReceivingModule()
    .AddInventoryShippingModule()
    .AddTransfersModule()
    .AddPhysicalCountModule()
    // Manufacturing modules
    .AddEngineeringModule()
    .AddCapacityPlanningModule()
    .AddSchedulingModule()
    .AddMaintenanceModule()
    // Purchasing modules
    .AddRequisitionsModule()
    .AddPurchasingReceivingModule()
    .AddContractsModule()
    // Quality modules
    .AddCAPAModule()
    .AddControlPlansModule()
    .AddCalibrationModule()
    // Sales modules
    .AddSalesShippingModule()
    .AddReturnsModule()
    .AddInvoicingModule()
    .AddCommissionsModule()
    // Platform modules
    .AddProjectManagementModule()
    .AddWorkflowModule()
    .AddDocumentManagementModule()
    .AddReportingModule()
    .AddAdminModule()
    .AddIntegrationModule()
    .AddNotificationsModule()
    ;

builder.Services.AddHttpContextAccessor();
builder.Services.AddSetupAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddScoped(typeof(IModuleStore<>), typeof(ModuleStore<>));
builder.Services.AddSetupModules();
builder.Services.AddProjectionRebuildOperations();
builder.Services.AddProjectionEpochInfrastructure();

// Real handlers have independent named consumers and atomic per-effect deduplication receipts.
// The schema must be deployed through reviewed migrations, never automatic startup updates.
builder.Services.AddReliableErpMessaging(config =>
{
    config.UseEntityFrameworkCore<OberstoneDbContext>();
    config.RegisterSetupHandlers();
    config.FailOnCatchUpError(builder.Configuration.GetValue("Messaging:FailOnCatchUpError", true));
    config.WithOutboxPollingInterval(TimeSpan.FromMilliseconds(Math.Clamp(builder.Configuration.GetValue("Messaging:OutboxPollingMilliseconds", 5000), 100, 60000)));
});
// 1.0.1 EF binaries reference the removed pre-EF10 SetPropertyCalls type. Keep its contracts/core/schema,
// replacing only relational storage implementations with tested EF10-native equivalents.
builder.Services.AddEf10MessagingStorage<OberstoneDbContext>();
// Native relay acknowledges a verified committed log mailbox, not ordinary consumer application.
// A sole fence-aware native delivery driver retains actual offsets and resumes after release/restart.
builder.Services.AddRootDurableHandoffDelivery();

builder.Services.AddOpenApi();
builder.Services.AddFastEndpoints();

var app = builder.Build();
app.UseMiddleware<SetupExceptionMiddleware>();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<SetupWriteMiddleware>();
app.UseFastEndpoints(options => options.Serializer.Options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
app.MapOpenApi().RequireAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "Live", databaseUpdatesAtStartup = false })).AllowAnonymous();
app.Run();

public partial class Program { }
