using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Quotes;

public static class SalesQuotesModuleRegistration
{
    public static IServiceCollection AddSalesQuotesModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddSalesQuotesEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesQuotesModuleRegistration).Assembly);
        return modelBuilder;
    }
}
