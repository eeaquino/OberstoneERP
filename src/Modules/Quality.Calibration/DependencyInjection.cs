using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Quality.Calibration;

public static class CalibrationModuleRegistration
{
    public static IServiceCollection AddCalibrationModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddCalibrationEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CalibrationModuleRegistration).Assembly);
        return modelBuilder;
    }
}
