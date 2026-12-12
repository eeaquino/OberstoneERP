using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.ControlPlans;

public static class ControlPlansModuleRegistration
{
    public static IServiceCollection AddControlPlansModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddControlPlansEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ControlPlansModuleRegistration).Assembly);
        return modelBuilder;
    }
}
