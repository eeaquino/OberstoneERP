using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Common;

public static class HRCommonModuleRegistration
{
    public static IServiceCollection AddHRCommonModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddHRCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HRCommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}
