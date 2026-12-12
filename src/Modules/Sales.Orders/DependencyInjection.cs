using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Orders;

public static class SalesOrdersModuleRegistration
{
    public static IServiceCollection AddSalesOrdersModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesOrdersEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesOrdersModuleRegistration).Assembly);
        return modelBuilder;
    }
}
