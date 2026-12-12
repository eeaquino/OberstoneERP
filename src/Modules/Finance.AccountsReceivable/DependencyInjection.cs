using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.AccountsReceivable;

public static class AccountsReceivableModuleRegistration
{
    public static IServiceCollection AddAccountsReceivableModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddAccountsReceivableEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountsReceivableModuleRegistration).Assembly);
        return modelBuilder;
    }
}