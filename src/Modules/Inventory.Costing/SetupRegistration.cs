using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Costing;
public static class SetupRegistration
{
 public static IServiceCollection AddInventoryCostingSetup(this IServiceCollection services)
 {
  services.AddScoped<CostingService>().AddScoped<CostingReferenceWriter>().AddScoped<AdjustmentTypeService>();
  services.AddScoped<IFrozenReferenceExporter,CostingSourceExporter>();
  services.AddScoped<IFrozenDerivedReferenceExporter,CostingDerivedReadinessExporter>();
  services.AddScoped<IOwnerExpectedProjectionBuilder,CostingExpectedProjectionBuilder>();
  services.AddScoped<IOwnerActualProjectionReader,CostingActualProjectionReader>();
  Register<CostingPartHandler,OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1>(services);
  Register<CostingScopeHandler,OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1>(services);
  Register<CostingBootstrapHandler,OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1>(services);
  Register<CostingInventoryReferenceHandler,OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1>(services);
  Register<CostingBomReleasedHandler,OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts.BomVersionReleasedV1>(services);
  Register<CostingRoutingReleasedHandler,OberstoneERP.Modules.Manufacturing.Routing.Contracts.RoutingVersionReleasedV1>(services);
  Register<CostingMethodReleasedHandler,OberstoneERP.Modules.Manufacturing.Engineering.Contracts.ManufacturingMethodReleasedV1>(services);
  Register<CostingMethodObsoletedHandler,OberstoneERP.Modules.Manufacturing.Engineering.Contracts.ManufacturingMethodObsoletedV1>(services);
  Register<CostingRateHandler,OberstoneERP.Modules.Manufacturing.Common.Contracts.ManufacturingCostRateChangedV1>(services);
  return services;
 }
 static void Register<THandler,TEvent>(IServiceCollection services)=>services.AddSingleton(new ProjectionHandlerRegistration(typeof(THandler),typeof(TEvent),"Inventory.Costing",RebuildHandlerRole.Projection));
 public static ModelBuilder AddInventoryCostingSetupEntities(this ModelBuilder model)
 {
  SetupModel.Configure(model.Entity<PartCostingPolicy>(),"InventoryPartCostingPolicies");
  model.Entity<PartCostingPolicy>().Property(x=>x.Mode).HasMaxLength(20);model.Entity<PartCostingPolicy>().Property(x=>x.Status).HasMaxLength(20);model.Entity<PartCostingPolicy>().Property(x=>x.CostingMethod).HasMaxLength(40);
  model.Entity<PartCostingPolicy>().Property(x=>x.ReadinessVersion).IsConcurrencyToken();
  model.Entity<PartCostingPolicy>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.PartId,x.SiteId,x.WarehouseId,x.EffectiveFrom});
  ProjectionModel.ConfigureProjection(model.Entity<CostingPartReference>(),"InventoryCostingPartReferences");model.Entity<CostingPartReference>().Property(x=>x.ArbitrationVersion).IsConcurrencyToken();model.Entity<CostingPartReference>().Property(x=>x.Number).HasMaxLength(50);model.Entity<CostingPartReference>().Property(x=>x.Name).HasMaxLength(200);
  ProjectionModel.ConfigureProjection(model.Entity<CostingCatalogReference>(),"InventoryCostingCatalogReferences");model.Entity<CostingCatalogReference>().Property(x=>x.Kind).HasMaxLength(30);
  ProjectionModel.ConfigureProjection(model.Entity<ReleasedCostInput>(),"InventoryCostingReleasedInputs");model.Entity<ReleasedCostInput>().Property(x=>x.Kind).HasMaxLength(30);model.Entity<ReleasedCostInput>().Property(x=>x.OutputBaseQuantity).HasPrecision(19,6);model.Entity<ReleasedCostInput>().Property(x=>x.OutputToPartBaseFactor).HasPrecision(19,10);model.Entity<ReleasedCostInput>().Property(x=>x.MinimumQuantity).HasPrecision(19,6);model.Entity<ReleasedCostInput>().Property(x=>x.MaximumQuantity).HasPrecision(19,6);
  ProjectionModel.ConfigureReceipt(model.Entity<CostingReceipt>(),"InventoryCostingHandlerReceipts");model.Entity<CostingReceipt>().Property(x=>x.Handler).HasMaxLength(100);ProjectionModel.HasGenerationUniqueIndex(model.Entity<CostingReceipt>(),nameof(CostingReceipt.Handler),nameof(CostingReceipt.EventId));
  ProjectionModel.ConfigureProjection(model.Entity<CostingRateReference>(),"InventoryCostingManufacturingRates");
  model.Entity<CostingRateReference>().Property(x=>x.Kind).HasMaxLength(40);model.Entity<CostingRateReference>().Property(x=>x.TargetKind).HasMaxLength(30);model.Entity<CostingRateReference>().Property(x=>x.RateKind).HasMaxLength(20);model.Entity<CostingRateReference>().Property(x=>x.Status).HasMaxLength(20);model.Entity<CostingRateReference>().Property(x=>x.AmountPerHour).HasPrecision(19,4);
  model.Entity<CostingRateReference>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.GenerationId,x.TargetKind,x.TargetId,x.RateKind,x.CurrencyId,x.EffectiveFrom});
  return model;
 }
}
