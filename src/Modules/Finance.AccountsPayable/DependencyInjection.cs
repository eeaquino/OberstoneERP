using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.AccountsPayable;

public static class AccountsPayableModuleRegistration
{
    public static IServiceCollection AddAccountsPayableModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddAccountsPayableEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountsPayableModuleRegistration).Assembly);
        return modelBuilder;
    }
}
