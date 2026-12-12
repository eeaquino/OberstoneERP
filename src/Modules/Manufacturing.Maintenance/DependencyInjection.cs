using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Maintenance;

public static class MaintenanceModuleRegistration
{
    public static IServiceCollection AddMaintenanceModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddMaintenanceEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaintenanceModuleRegistration).Assembly);
        return modelBuilder;
    }
}
