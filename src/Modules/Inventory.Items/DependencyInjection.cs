using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Items;

public static class InventoryItemsModuleRegistration
{
    public static IServiceCollection AddInventoryItemsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryItemsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryItemsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
