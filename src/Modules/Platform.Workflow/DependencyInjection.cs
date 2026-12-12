using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.Workflow;

public static class WorkflowModuleRegistration
{
    public static IServiceCollection AddWorkflowModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddWorkflowEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WorkflowModuleRegistration).Assembly);
        return modelBuilder;
    }
}
