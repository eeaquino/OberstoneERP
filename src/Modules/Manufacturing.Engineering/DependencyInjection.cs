using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Engineering;

public static class EngineeringModuleRegistration
{
    public static IServiceCollection AddEngineeringModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddEngineeringEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EngineeringModuleRegistration).Assembly);
        return modelBuilder;
    }
}
