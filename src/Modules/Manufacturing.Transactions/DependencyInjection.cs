using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.Transactions;

public static class ManufacturingTransactionsModuleRegistration
{
    public static IServiceCollection AddManufacturingTransactionsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddManufacturingTransactionsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ManufacturingTransactionsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
