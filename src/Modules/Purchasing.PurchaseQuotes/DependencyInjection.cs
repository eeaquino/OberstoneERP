using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes;

public static class PurchaseQuotesModuleRegistration
{
    public static IServiceCollection AddPurchaseQuotesModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPurchaseQuotesEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PurchaseQuotesModuleRegistration).Assembly);
        return modelBuilder;
    }
}
