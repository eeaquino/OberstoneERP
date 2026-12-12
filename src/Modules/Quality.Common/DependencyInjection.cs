using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.Common;

public static class QualityCommonModuleRegistration
{
    public static IServiceCollection AddQualityCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddQualityCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QualityCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
