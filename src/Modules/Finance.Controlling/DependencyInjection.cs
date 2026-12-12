using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Controlling;

public static class ControllingModuleRegistration
{
    public static IServiceCollection AddControllingModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddControllingEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ControllingModuleRegistration).Assembly);
        return modelBuilder;
    }
}