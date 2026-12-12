using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.GeneralLedger;

public static class GeneralLedgerModuleRegistration
{
    public static IServiceCollection AddGeneralLedgerModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddGeneralLedgerEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GeneralLedgerModuleRegistration).Assembly);
        return modelBuilder;
    }
}
