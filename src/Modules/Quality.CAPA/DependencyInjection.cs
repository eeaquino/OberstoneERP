using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.CAPA;

public static class CAPAModuleRegistration
{
    public static IServiceCollection AddCAPAModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddCAPAEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CAPAModuleRegistration).Assembly);
        return modelBuilder;
    }
}
