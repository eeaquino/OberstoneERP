using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Benefits;

public static class BenefitsModuleRegistration
{
    public static IServiceCollection AddBenefitsModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddBenefitsEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BenefitsModuleRegistration).Assembly);
        return modelBuilder;
    }
}
