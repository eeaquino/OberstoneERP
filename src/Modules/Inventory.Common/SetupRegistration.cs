using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common;
public sealed class InventoryCommonModule;
public static class InventoryCommonSetupRegistration
{
    public static IServiceCollection AddInventoryCommonSetup(this IServiceCollection services)
    {
        services.AddScoped<InventoryCatalogService>();
        services.AddScoped<IFrozenReferenceExporter, InventoryCommonFrozenReferenceExporter>();
        services.AddScoped<InventoryScopeReferenceHandler>();
        services.AddScoped<InventoryPartReferenceHandler>();
        services.AddScoped<IOwnerExpectedProjectionBuilder, InventoryCommonExpectedProjectionBuilder>();
        services.AddScoped<IOwnerActualProjectionReader, InventoryCommonActualProjectionReader>();
        // No generation verifier: trusted dataset reader and actual progress proof remain ROOT infrastructure prerequisites.
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(InventoryScopeReferenceHandler), typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1), "Inventory.Common", RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(InventoryPartReferenceHandler), typeof(OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1), "Inventory.Common", RebuildHandlerRole.Projection));
        return services;
    }
    /// <summary>Apply after legacy catalog configurations. Only setup catalog cross-owner navigations are removed here.</summary>
    public static ModelBuilder AddInventoryCommonSetupEntities(this ModelBuilder model)
    {
        SetupModel.Configure(model.Entity<InventoryReferenceBootstrapReceipt>(),"InventoryCommonReferenceBootstrapReceipts");
        model.Entity<InventoryReferenceBootstrapReceipt>().Property(x=>x.Resource).HasMaxLength(50).IsRequired();
        ProjectionModel.ConfigureProjection(model.Entity<InventoryScopeReference>(),"InventoryCommonScopeReferences");
        model.Entity<InventoryScopeReference>().Property(x=>x.Kind).HasMaxLength(20).IsRequired();
        model.Entity<InventoryScopeReference>().Property(x=>x.Code).HasMaxLength(50).IsRequired();
        model.Entity<InventoryScopeReference>().Property(x=>x.Name).HasMaxLength(200).IsRequired();
        model.Entity<InventoryScopeReference>().Property(x=>x.TimeZoneId).HasMaxLength(100);
        ProjectionModel.ConfigureProjection(model.Entity<InventoryPartReference>(),"InventoryCommonPartReferences");
        model.Entity<InventoryPartReference>().Property(x=>x.PartNumber).HasMaxLength(50).IsRequired();
        model.Entity<InventoryPartReference>().Property(x=>x.SetupStatus).HasMaxLength(30).IsRequired();
        model.Entity<Warehouse>().Ignore(x=>x.Company);model.Entity<Warehouse>().Ignore(x=>x.Site);
        model.Entity<StorageLocation>().Ignore(x=>x.Company);model.Entity<StorageBin>().Ignore(x=>x.Company);model.Entity<StorageZone>().Ignore(x=>x.Company);
        model.Entity<UnitOfMeasure>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<UnitOfMeasureConversion>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Warehouse>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<StorageLocation>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<StorageBin>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Warehouse>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
        model.Entity<StorageLocation>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.WarehouseId,x.Code}).IsUnique();
        model.Entity<StorageBin>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.WarehouseId,x.Code}).IsUnique();
        model.Entity<UnitOfMeasureConversion>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.PairUomLowId,x.PairUomHighId,x.ItemScopeId}).IsUnique();
        return model;
    }
}
