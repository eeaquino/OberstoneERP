using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.WorkOrders;

public static class WorkOrdersModuleRegistration
{
    public static IServiceCollection AddWorkOrdersModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddWorkOrdersEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WorkOrdersModuleRegistration).Assembly);
        return modelBuilder;
    }
}
