using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Organization;

public static class OrganizationModuleRegistration
{
    public static IServiceCollection AddOrganizationModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddOrganizationEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrganizationModuleRegistration).Assembly);
        return modelBuilder;
    }
}
