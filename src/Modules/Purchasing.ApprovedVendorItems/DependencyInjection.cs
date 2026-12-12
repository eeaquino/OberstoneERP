using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.ApprovedVendorItems;

public static class ApprovedVendorItemsModuleRegistration
{
    public static IServiceCollection AddApprovedVendorItemsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddApprovedVendorItemsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApprovedVendorItemsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
