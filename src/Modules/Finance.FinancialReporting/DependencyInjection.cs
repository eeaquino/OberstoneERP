using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.FinancialReporting;

public static class FinancialReportingModuleRegistration
{
    public static IServiceCollection AddFinancialReportingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddFinancialReportingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinancialReportingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
