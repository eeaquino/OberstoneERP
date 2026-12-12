using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.Receiving;

public static class PurchasingReceivingModuleRegistration
{
    public static IServiceCollection AddPurchasingReceivingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPurchasingReceivingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PurchasingReceivingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
