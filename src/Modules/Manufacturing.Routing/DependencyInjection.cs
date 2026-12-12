using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Routing;

public static class RoutingModuleRegistration
{
    public static IServiceCollection AddRoutingModule(this IServiceCollection services)
    {
        return services.AddRoutingSetup();
    }

    public static ModelBuilder AddRoutingEntities(this ModelBuilder modelBuilder)
    {
        return modelBuilder.AddRoutingSetupEntities();
    }
}
