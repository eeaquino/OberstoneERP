using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Scheduling;

public static class SchedulingModuleRegistration
{
    public static IServiceCollection AddSchedulingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSchedulingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SchedulingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
