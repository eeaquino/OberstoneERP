using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;

public static class BillOfMaterialsModuleRegistration
{
    public static IServiceCollection AddBillOfMaterialsModule(this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddBillOfMaterialsEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillOfMaterialsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
