using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.Contracts;

public static class ContractsModuleRegistration
{
    public static IServiceCollection AddContractsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddContractsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContractsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
