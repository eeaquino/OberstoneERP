using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.ChartOfAccounts;

public static class ChartOfAccountsModuleRegistration
{
    public static IServiceCollection AddChartOfAccountsModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddChartOfAccountsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChartOfAccountsModuleRegistration).Assembly);
        return modelBuilder;
    }
}