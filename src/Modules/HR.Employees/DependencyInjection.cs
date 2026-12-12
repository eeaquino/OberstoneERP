using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Employees;

public static class HREmployeesModuleRegistration
{
    public static IServiceCollection AddHREmployeesModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddHREmployeesEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HREmployeesModuleRegistration).Assembly);
        return modelBuilder;
    }
}
