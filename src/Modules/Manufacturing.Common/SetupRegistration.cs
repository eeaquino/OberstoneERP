using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common;

public sealed class ManufacturingCommonModule;
public static class ManufacturingCommonSetupRegistration
{
    public static IServiceCollection AddManufacturingCommonSetup(this IServiceCollection services)
    {
        services.AddScoped<ManufacturingCatalogService>().AddScoped<ManufacturingCostRateService>().AddScoped<IFrozenReferenceExporter, ManufacturingFrozenReferenceExporter>();
        services.AddScoped<IOwnerExpectedProjectionBuilder, ManufacturingCommonExpectedProjectionBuilder>();
        services.AddScoped<IOwnerActualProjectionReader, ManufacturingCommonActualProjectionReader>();
        services.AddScoped<ManufacturingScopeReferenceHandler>();
        services.AddScoped<ManufacturingUomReferenceHandler>();
        services.AddScoped<ManufacturingCurrencyReferenceHandler>();
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ManufacturingScopeReferenceHandler), typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1), "Manufacturing.Common", RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ManufacturingUomReferenceHandler), typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1), "Manufacturing.Common", RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ManufacturingCurrencyReferenceHandler), typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1), "Manufacturing.Common", RebuildHandlerRole.Projection));
        return services;
    }
    public static ModelBuilder AddManufacturingCommonSetupEntities(this ModelBuilder model)
    {
        ProjectionModel.ConfigureProjection(model.Entity<ManufacturingScopeReference>(), "ManufacturingScopeReferences");
        model.Entity<ManufacturingScopeReference>().Property(x => x.Kind).HasMaxLength(30);
        model.Entity<ManufacturingScopeReference>().Property(x => x.Code).HasMaxLength(50);
        model.Entity<ManufacturingScopeReference>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<ManufacturingScopeReference>().Property(x => x.TimeZoneId).HasMaxLength(100);
        model.Entity<ManufacturingScopeReference>().HasIndex(x => new { x.TenantId, x.CompanyId, x.Kind });
        ProjectionModel.ConfigureProjection(model.Entity<ManufacturingUomReference>(), "ManufacturingUomReferences");
        model.Entity<ManufacturingUomReference>().Property(x => x.Code).HasMaxLength(50);
        model.Entity<ManufacturingUomReference>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<ManufacturingUomReference>().HasIndex(x => new { x.TenantId, x.Code });
        ProjectionModel.ConfigureProjection(model.Entity<ManufacturingCurrencyReference>(), "ManufacturingCurrencyReferences");
        model.Entity<ManufacturingCurrencyReference>().Property(x => x.Code).HasMaxLength(20);
        model.Entity<ManufacturingCurrencyReference>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<ManufacturingCurrencyReference>().Property(x => x.Symbol).HasMaxLength(10);
        model.Entity<ManufacturingCurrencyReference>().HasIndex(x => new { x.TenantId, x.Code });
        SetupModel.Configure(model.Entity<ManufacturingCostRate>(), "ManufacturingCostRates");
        model.Entity<ManufacturingCostRate>().Property(x => x.TargetKind).HasMaxLength(20).IsRequired();
        model.Entity<ManufacturingCostRate>().Property(x => x.RateKind).HasMaxLength(20).IsRequired();
        model.Entity<ManufacturingCostRate>().Property(x => x.Status).HasMaxLength(20).IsRequired();
        model.Entity<ManufacturingCostRate>().Property(x => x.AmountPerHour).HasPrecision(18, 6);
        model.Entity<ManufacturingCostRate>().HasIndex(x => new { x.TenantId, x.CompanyId, x.TargetKind, x.TargetId, x.RateKind, x.CurrencyId, x.Status, x.EffectiveFrom });
        SetupModel.Configure(model.Entity<ManufacturingCostRateGuard>(), "ManufacturingCostRateGuards");
        model.Entity<ManufacturingCostRateGuard>().Property(x => x.TargetKind).HasMaxLength(20).IsRequired();
        model.Entity<ManufacturingCostRateGuard>().Property(x => x.RateKind).HasMaxLength(20).IsRequired();
        model.Entity<ManufacturingCostRateGuard>().HasIndex(x => new { x.TenantId, x.CompanyId, x.TargetKind, x.TargetId, x.RateKind, x.CurrencyId }).IsUnique();
        return model;
    }
}
