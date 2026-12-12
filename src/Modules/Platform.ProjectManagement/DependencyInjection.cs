using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.ProjectManagement;

public static class ProjectManagementModuleRegistration
{
    public static IServiceCollection AddProjectManagementModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddProjectManagementEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProjectManagementModuleRegistration).Assembly);
        return modelBuilder;
    }
}
