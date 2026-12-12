using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Payroll;

public static class PayrollModuleRegistration
{
    public static IServiceCollection AddPayrollModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPayrollEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PayrollModuleRegistration).Assembly);
        return modelBuilder;
    }
}
