using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Users;

public static class HRUsersModuleRegistration
{
    public static IServiceCollection AddHRUsersModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddHRUsersEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HRUsersModuleRegistration).Assembly);
        return modelBuilder;
    }
}
