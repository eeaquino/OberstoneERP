using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Common;

public static class SalesCommonModuleRegistration
{
    public static IServiceCollection AddSalesCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
