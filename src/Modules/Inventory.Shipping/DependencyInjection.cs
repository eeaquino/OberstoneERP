using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Shipping;

public static class InventoryShippingModuleRegistration
{
    public static IServiceCollection AddInventoryShippingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryShippingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryShippingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
