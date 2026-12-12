using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.PurchaseOrders;

public static class PurchaseOrdersModuleRegistration
{
    public static IServiceCollection AddPurchaseOrdersModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddPurchaseOrdersEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PurchaseOrdersModuleRegistration).Assembly);
        return modelBuilder;
    }
}
