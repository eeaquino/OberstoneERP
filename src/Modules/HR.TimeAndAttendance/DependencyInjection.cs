using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.TimeAndAttendance;

public static class TimeAndAttendanceModuleRegistration
{
    public static IServiceCollection AddTimeAndAttendanceModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddTimeAndAttendanceEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TimeAndAttendanceModuleRegistration).Assembly);
        return modelBuilder;
    }
}
