using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Sales.Invoicing;

public static class InvoicingModuleRegistration
{
    public static IServiceCollection AddInvoicingModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddInvoicingEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InvoicingModuleRegistration).Assembly);
        return modelBuilder;
    }
}
