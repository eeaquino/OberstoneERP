using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Inventory.Transfers;

public static class TransfersModuleRegistration
{
    public static IServiceCollection AddTransfersModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddTransfersEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TransfersModuleRegistration).Assembly);
        return modelBuilder;
    }
}
