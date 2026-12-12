using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.Platform.DocumentManagement;

public static class DocumentManagementModuleRegistration
{
    public static IServiceCollection AddDocumentManagementModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddDocumentManagementEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocumentManagementModuleRegistration).Assembly);
        return modelBuilder;
    }
}
