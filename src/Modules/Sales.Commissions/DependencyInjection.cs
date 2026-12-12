using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Commissions;

public static class CommissionsModuleRegistration
{
    public static IServiceCollection AddCommissionsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddCommissionsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CommissionsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
