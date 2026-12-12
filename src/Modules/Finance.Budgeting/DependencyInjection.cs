using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Finance.Budgeting;

public static class BudgetingModuleRegistration
{
    public static IServiceCollection AddBudgetingModule(this IServiceCollection services)
    {
        // Register module-specific services here
        return services;
    }

    public static ModelBuilder AddBudgetingEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BudgetingModuleRegistration).Assembly);
        return modelBuilder;
    }
}