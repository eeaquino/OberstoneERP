using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.LotSerial;

public static class InventoryLotSerialModuleRegistration
{
    public static IServiceCollection AddInventoryLotSerialModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryLotSerialEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryLotSerialModuleRegistration).Assembly);
        return modelBuilder;
    }
}
