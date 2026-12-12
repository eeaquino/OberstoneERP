using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.Inspections;

public static class QualityInspectionsModuleRegistration
{
    public static IServiceCollection AddQualityInspectionsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddQualityInspectionsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QualityInspectionsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
