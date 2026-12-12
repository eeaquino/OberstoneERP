using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Performance;

public static class PerformanceModuleRegistration
{
    public static IServiceCollection AddPerformanceModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPerformanceEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PerformanceModuleRegistration).Assembly);
        return modelBuilder;
    }
}
