using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.Admin;

public static class AdminModuleRegistration
{
    public static IServiceCollection AddAdminModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddAdminEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AdminModuleRegistration).Assembly);
        return modelBuilder;
    }
}
