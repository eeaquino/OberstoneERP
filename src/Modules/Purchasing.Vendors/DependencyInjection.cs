using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.Vendors;

public static class PurchasingVendorsModuleRegistration
{
    public static IServiceCollection AddPurchasingVendorsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPurchasingVendorsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PurchasingVendorsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
