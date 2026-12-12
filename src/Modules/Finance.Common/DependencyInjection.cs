using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Common;

public static class CommonModuleRegistration
{
    public static IServiceCollection AddCommonModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddCommonEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CommonModuleRegistration).Assembly);
        return modelBuilder;
    }
}