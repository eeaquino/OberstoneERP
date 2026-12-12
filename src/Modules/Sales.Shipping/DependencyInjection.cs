using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Shipping;

public static class SalesShippingModuleRegistration
{
    public static IServiceCollection AddSalesShippingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesShippingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesShippingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
