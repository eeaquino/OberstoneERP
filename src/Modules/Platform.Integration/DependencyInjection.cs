using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.Integration;

public static class IntegrationModuleRegistration
{
    public static IServiceCollection AddIntegrationModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddIntegrationEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntegrationModuleRegistration).Assembly);
        return modelBuilder;
    }
}
