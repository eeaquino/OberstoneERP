using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Taxes;

public static class TaxesModuleRegistration
{
    public static IServiceCollection AddTaxesModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddTaxesEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaxesModuleRegistration).Assembly);
        return modelBuilder;
    }
}