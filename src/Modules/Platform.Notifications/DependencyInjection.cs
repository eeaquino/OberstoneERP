using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.Notifications;

public static class NotificationsModuleRegistration
{
    public static IServiceCollection AddNotificationsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddNotificationsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
