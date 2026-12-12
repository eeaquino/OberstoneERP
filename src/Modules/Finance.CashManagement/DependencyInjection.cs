using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.CashManagement;

public static class CashManagementModuleRegistration
{
    public static IServiceCollection AddCashManagementModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddCashManagementEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CashManagementModuleRegistration).Assembly);
        return modelBuilder;
    }
}
