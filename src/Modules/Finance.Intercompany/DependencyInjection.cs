using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Intercompany;

public static class IntercompanyModuleRegistration
{
    public static IServiceCollection AddIntercompanyModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddIntercompanyEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntercompanyModuleRegistration).Assembly);
        return modelBuilder;
    }
}