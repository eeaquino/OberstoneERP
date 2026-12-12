using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.Reporting;

public static class ReportingModuleRegistration
{
    public static IServiceCollection AddReportingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddReportingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReportingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
