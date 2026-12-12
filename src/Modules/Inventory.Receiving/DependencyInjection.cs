using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Receiving;

public static class InventoryReceivingModuleRegistration
{
    public static IServiceCollection AddInventoryReceivingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryReceivingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryReceivingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
