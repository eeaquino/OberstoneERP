using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Common;

public static class ManufacturingCommonModuleRegistration
{
    public static IServiceCollection AddManufacturingCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddManufacturingCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ManufacturingCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
