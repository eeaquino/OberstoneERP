using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.CapacityPlanning;

public static class CapacityPlanningModuleRegistration
{
    public static IServiceCollection AddCapacityPlanningModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddCapacityPlanningEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CapacityPlanningModuleRegistration).Assembly);
        return modelBuilder;
    }
}
