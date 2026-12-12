using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.FixedAssets;

public static class FixedAssetsModuleRegistration
{
    public static IServiceCollection AddFixedAssetsModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddFixedAssetsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FixedAssetsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
