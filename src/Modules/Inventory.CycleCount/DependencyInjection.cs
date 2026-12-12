using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.CycleCount;

public static class InventoryCycleCountModuleRegistration
{
    public static IServiceCollection AddInventoryCycleCountModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryCycleCountEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryCycleCountModuleRegistration).Assembly);
        return modelBuilder;
    }
}
