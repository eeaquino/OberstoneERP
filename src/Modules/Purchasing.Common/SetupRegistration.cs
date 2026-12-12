using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Setup;
namespace OberstoneERP.Modules.Purchasing.Common;
public sealed class PurchasingCommonModule;
public static class PurchasingCommonSetupRegistration
{
 public static IServiceCollection AddPurchasingCommonSetup(this IServiceCollection services)
 {
  services.AddScoped<SupplierCatalogService>();
  services.AddScoped<IFrozenReferenceExporter, PurchasingFrozenReferenceExporter>();
   services.AddScoped<IOwnerExpectedProjectionBuilder, PurchasingCommonExpectedProjectionBuilder>();
   services.AddScoped<IOwnerActualProjectionReader, PurchasingCommonActualProjectionReader>();
  services.AddScoped<PurchasingScopeReferenceHandler>();
  services.AddScoped<PurchasingCurrencyReferenceHandler>();
  services.AddScoped<PurchasingUomReferenceHandler>();
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(PurchasingScopeReferenceHandler), typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1), "Purchasing.Common", RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(PurchasingCurrencyReferenceHandler), typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1), "Purchasing.Common", RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(PurchasingUomReferenceHandler), typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1), "Purchasing.Common", RebuildHandlerRole.Projection));
  return services;
 }
 public static ModelBuilder AddPurchasingCommonSetupEntities(this ModelBuilder model)
 {
  SetupModel.Configure(model.Entity<SupplySupplier>(),"PurchasingSupplySuppliers");
  SetupModel.Configure(model.Entity<SupplierService>(),"PurchasingSupplierServices");
  ProjectionModel.ConfigureProjection(model.Entity<PurchasingCatalogReference>(),"PurchasingCatalogReferences");
  SetupModel.Configure(model.Entity<PurchasingBootstrapReceipt>(),"PurchasingBootstrapReceipts");
  model.Entity<SupplySupplier>().Property(x=>x.Code).HasMaxLength(50).IsRequired();
  model.Entity<SupplySupplier>().Property(x=>x.Name).HasMaxLength(200).IsRequired();
  model.Entity<SupplySupplier>().Property(x=>x.Status).HasMaxLength(20).IsRequired();
  model.Entity<SupplySupplier>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
  model.Entity<SupplySupplier>().HasAlternateKey(x=>new{x.TenantId,x.CompanyId,x.Id});
  model.Entity<SupplierService>().Property(x=>x.Code).HasMaxLength(50).IsRequired();
  model.Entity<SupplierService>().Property(x=>x.Name).HasMaxLength(200).IsRequired();
  model.Entity<SupplierService>().Property(x=>x.Status).HasMaxLength(20).IsRequired();
  model.Entity<SupplierService>().Property(x=>x.UnitPrice).HasPrecision(18,6);
  model.Entity<SupplierService>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
  model.Entity<SupplierService>().HasOne<SupplySupplier>().WithMany().HasForeignKey(x=>new{x.TenantId,x.CompanyId,x.SupplierId}).HasPrincipalKey(x=>new{x.TenantId,x.CompanyId,x.Id}).OnDelete(DeleteBehavior.Restrict);
  model.Entity<PurchasingCatalogReference>().Property(x=>x.Kind).HasMaxLength(20).IsRequired();
  model.Entity<PurchasingCatalogReference>().Property(x=>x.Code).HasMaxLength(50).IsRequired();
  model.Entity<PurchasingCatalogReference>().Property(x=>x.Name).HasMaxLength(200).IsRequired();
  model.Entity<PurchasingBootstrapReceipt>().Property(x=>x.Resource).HasMaxLength(50).IsRequired();
  return model;
 }
}
