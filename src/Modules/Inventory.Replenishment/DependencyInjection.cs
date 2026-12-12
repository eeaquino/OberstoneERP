using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Replenishment;

public static class InventoryReplenishmentModuleRegistration
{
    public static IServiceCollection AddInventoryReplenishmentModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryReplenishmentEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryReplenishmentModuleRegistration).Assembly);
        return modelBuilder;
    }
}
