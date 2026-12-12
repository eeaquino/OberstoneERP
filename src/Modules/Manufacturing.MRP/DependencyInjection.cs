using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.MRP;

public static class MRPModuleRegistration
{
    public static IServiceCollection AddMRPModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddMRPEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MRPModuleRegistration).Assembly);
        return modelBuilder;
    }
}
