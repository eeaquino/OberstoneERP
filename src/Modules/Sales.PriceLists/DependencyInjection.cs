using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.PriceLists;

public static class SalesPriceListsModuleRegistration
{
    public static IServiceCollection AddSalesPriceListsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesPriceListsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesPriceListsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
