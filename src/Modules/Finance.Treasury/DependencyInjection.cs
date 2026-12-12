using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Treasury;

public static class TreasuryModuleRegistration
{
    public static IServiceCollection AddTreasuryModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddTreasuryEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TreasuryModuleRegistration).Assembly);
        return modelBuilder;
    }
}
