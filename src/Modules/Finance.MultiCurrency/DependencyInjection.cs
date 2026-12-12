using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.MultiCurrency;

public static class MultiCurrencyModuleRegistration
{
    public static IServiceCollection AddMultiCurrencyModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddMultiCurrencyEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MultiCurrencyModuleRegistration).Assembly);
        return modelBuilder;
    }
}
