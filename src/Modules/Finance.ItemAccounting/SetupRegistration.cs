using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public static class SetupRegistration
{
 public static IServiceCollection AddItemAccountingSetup(this IServiceCollection services)
 {
  services.AddScoped<AccountingService>().AddScoped<ReferenceWriter>().AddScoped<AdjustmentPolicyService>().AddScoped<TransactionPreviewService>();
  services.AddScoped<IFrozenReferenceExporter,ItemAccountingFrozenReferenceExporter>();
  services.AddScoped<IFrozenDerivedReferenceExporter,ItemAccountingFrozenDerivedReferenceExporter>();
  services.AddScoped<IOwnerExpectedProjectionBuilder,ItemAccountingExpectedProjectionBuilder>();
  services.AddScoped<IOwnerActualProjectionReader,ItemAccountingActualProjectionReader>();
  Register<AccountReferenceHandler,OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts.AccountReferenceChangedV1>(services);
  Register<PartReferenceHandler,OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1>(services);
  Register<ItemGroupReferenceHandler,OberstoneERP.Modules.Inventory.Items.Contracts.ItemGroupChangedV1>(services);
  Register<ProductFamilyReferenceHandler,OberstoneERP.Modules.Inventory.Items.Contracts.ProductFamilyChangedV1>(services);
  Register<ScopeReferenceHandler,OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1>(services);
  Register<WarehouseReferenceHandler,OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1>(services);
  Register<DimensionReferenceHandler,OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1>(services);
  Register<CostingPolicyReferenceHandler,OberstoneERP.Modules.Inventory.Costing.Contracts.CostingPolicyChangedV1>(services);
  Register<AdjustmentTypeReferenceHandler,OberstoneERP.Modules.Inventory.Costing.Contracts.CostAdjustmentTypeChangedV1>(services);
  Register<CurrencyReferenceHandler,OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1>(services);
  return services;
 }
 static void Register<THandler,TEvent>(IServiceCollection services) => services.AddSingleton(new ProjectionHandlerRegistration(typeof(THandler),typeof(TEvent),"Finance.ItemAccounting",RebuildHandlerRole.Projection));
 public static ModelBuilder AddItemAccountingSetupEntities(this ModelBuilder model)
 {
  SetupModel.Configure(model.Entity<PostingProfile>(),"FinancePostingProfiles");
  model.Entity<PostingProfile>().Property(x=>x.Code).HasMaxLength(50);model.Entity<PostingProfile>().Property(x=>x.Name).HasMaxLength(200);
  model.Entity<PostingProfile>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code,x.Revision}).IsUnique();
  model.Entity<PostingProfile>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.FamilyId,x.Revision}).IsUnique();
  SetupModel.Configure(model.Entity<PostingGroup>(),"FinancePostingGroups");model.Entity<PostingGroup>().Property(x=>x.Code).HasMaxLength(50);model.Entity<PostingGroup>().Property(x=>x.Name).HasMaxLength(200);model.Entity<PostingGroup>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
  SetupModel.Configure(model.Entity<AssignmentScopeGuard>(),"FinanceAssignmentScopeGuards");model.Entity<AssignmentScopeGuard>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.TargetKind,x.TargetId,x.SiteKey}).IsUnique();
  SetupModel.Configure(model.Entity<AccountingAssignment>(),"FinanceAccountingAssignments");model.Entity<AccountingAssignment>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.TargetKind,x.TargetId,x.SiteId,x.EffectiveFrom});
  ProjectionModel.ConfigureProjection(model.Entity<CurrencyProjection>(),"FinanceItemCurrencyReferences");model.Entity<CurrencyProjection>().Property(x=>x.Code).HasMaxLength(50);
  ProjectionModel.ConfigureProjection(model.Entity<AccountProjection>(),"FinanceItemAccountReferences");
  ProjectionModel.ConfigureProjection(model.Entity<PartProjection>(),"FinanceItemPartReferences");
  ProjectionModel.ConfigureProjection(model.Entity<GroupProjection>(),"FinanceItemGroupReferences");
  ProjectionModel.ConfigureProjection(model.Entity<ScopeProjection>(),"FinanceItemScopeReferences");model.Entity<ScopeProjection>().Property(x=>x.Kind).HasMaxLength(30);
  SetupModel.Configure(model.Entity<ResolutionSnapshot>(),"FinanceItemResolutionSnapshots");model.Entity<ResolutionSnapshot>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.PartId,x.Version}).IsUnique();
  ProjectionModel.ConfigureProjection(model.Entity<DimensionProjection>(),"FinanceItemDimensionReferences");model.Entity<DimensionProjection>().Property(x=>x.Kind).HasMaxLength(30);model.Entity<DimensionProjection>().Property(x=>x.Code).HasMaxLength(50);model.Entity<DimensionProjection>().Property(x=>x.Name).HasMaxLength(200);
  ProjectionModel.ConfigureProjection(model.Entity<CostingProjection>(),"FinanceItemCostingReferences");model.Entity<CostingProjection>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.GenerationId,x.PartId});
  ProjectionModel.ConfigureProjection(model.Entity<AdjustmentTypeProjection>(),"FinanceAdjustmentTypeReferences");model.Entity<AdjustmentTypeProjection>().Property(x=>x.Code).HasMaxLength(50);model.Entity<AdjustmentTypeProjection>().Property(x=>x.Name).HasMaxLength(200);model.Entity<AdjustmentTypeProjection>().Property(x=>x.Direction).HasMaxLength(30);
  SetupModel.Configure(model.Entity<AdjustmentPostingPolicy>(),"FinanceAdjustmentPostingPolicies");model.Entity<AdjustmentPostingPolicy>().Property(x=>x.Code).HasMaxLength(50);model.Entity<AdjustmentPostingPolicy>().Property(x=>x.Name).HasMaxLength(200);model.Entity<AdjustmentPostingPolicy>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code,x.Revision}).IsUnique();model.Entity<AdjustmentPostingPolicy>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.FamilyId,x.Revision}).IsUnique();model.Entity<AdjustmentPostingPolicy>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.AdjustmentTypeId,x.SiteId,x.EffectiveFrom});
  ProjectionModel.ConfigureReceipt(model.Entity<HandlerReceipt>(),"FinanceItemAccountingReceipts");model.Entity<HandlerReceipt>().Property(x=>x.Handler).HasMaxLength(120);model.Entity<HandlerReceipt>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.GenerationId,x.Handler,x.EventId}).IsUnique();
  return model;
 }
}
