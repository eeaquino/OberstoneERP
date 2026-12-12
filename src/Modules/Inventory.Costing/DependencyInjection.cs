using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Costing;

public static class InventoryCostingModuleRegistration
{
    public static IServiceCollection AddInventoryCostingModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryCostingEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryCostingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
