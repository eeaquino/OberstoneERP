using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Returns;

public static class ReturnsModuleRegistration
{
    public static IServiceCollection AddReturnsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddReturnsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReturnsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
