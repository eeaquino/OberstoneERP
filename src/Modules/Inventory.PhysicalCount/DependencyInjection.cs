using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.PhysicalCount;

public static class PhysicalCountModuleRegistration
{
    public static IServiceCollection AddPhysicalCountModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPhysicalCountEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PhysicalCountModuleRegistration).Assembly);
        return modelBuilder;
    }
}
