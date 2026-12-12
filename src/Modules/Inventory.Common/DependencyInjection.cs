using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Common;

public static class InventoryCommonModuleRegistration
{
    public static IServiceCollection AddInventoryCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInventoryCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
