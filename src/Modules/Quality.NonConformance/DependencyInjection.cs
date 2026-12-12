using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.NonConformance;

public static class QualityNonConformanceModuleRegistration
{
    public static IServiceCollection AddQualityNonConformanceModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddQualityNonConformanceEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QualityNonConformanceModuleRegistration).Assembly);
        return modelBuilder;
    }
}
