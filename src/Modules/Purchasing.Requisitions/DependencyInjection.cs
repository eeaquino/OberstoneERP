using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Purchasing.Requisitions;

public static class RequisitionsModuleRegistration
{
    public static IServiceCollection AddRequisitionsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddRequisitionsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RequisitionsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
