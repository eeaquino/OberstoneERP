using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.CRM;

public static class SalesCRMModuleRegistration
{
    public static IServiceCollection AddSalesCRMModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesCRMEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesCRMModuleRegistration).Assembly);
        return modelBuilder;
    }
}
