using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Training;

public static class TrainingModuleRegistration
{
    public static IServiceCollection AddTrainingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddTrainingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TrainingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
