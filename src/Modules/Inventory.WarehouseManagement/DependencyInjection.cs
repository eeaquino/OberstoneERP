using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.WarehouseManagement;

public static class WarehouseManagementModuleRegistration
{
    public static IServiceCollection AddWarehouseManagementModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddWarehouseManagementEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WarehouseManagementModuleRegistration).Assembly);
        return modelBuilder;
    }
}
