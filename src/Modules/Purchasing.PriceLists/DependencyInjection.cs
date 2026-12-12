using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.PriceLists;

public static class PriceListsModuleRegistration
{
    public static IServiceCollection AddPriceListsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPriceListsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PriceListsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
