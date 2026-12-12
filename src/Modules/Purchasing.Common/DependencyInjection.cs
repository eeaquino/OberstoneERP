using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.Common;

public static class PurchasingCommonModuleRegistration
{
    public static IServiceCollection AddPurchasingCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPurchasingCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PurchasingCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
