using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Setup;
namespace OberstoneERP.Modules.Finance.Common;
public sealed class FinanceCommonModule;
public static class FinanceCommonSetupRegistration
{
    public static IServiceCollection AddFinanceCommonSetup(this IServiceCollection services) { services.AddScoped<ScopeCatalogService>();services.AddScoped<OberstoneERP.Setup.IFrozenReferenceExporter,FinanceCommonFrozenReferenceExporter>();return services; }
    /// <summary>Apply after legacy owner configurations; no competing company/site entities are introduced.</summary>
    public static ModelBuilder AddFinanceCommonSetupEntities(this ModelBuilder model)
    {
        OberstoneERP.Setup.SetupModel.Configure(model.Entity<FinanceReferenceBootstrapReceipt>(),"FinanceCommonReferenceBootstrapReceipts");
        model.Entity<FinanceReferenceBootstrapReceipt>().Property(x=>x.Resource).HasMaxLength(50).IsRequired();
        model.Entity<Tenant>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Currency>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Currency>().HasIndex(x=>new{x.TenantId,x.Code}).IsUnique();
        model.Entity<Company>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Site>().Property(x=>x.Version).IsConcurrencyToken();
        model.Entity<Company>().HasIndex(x=>new{x.TenantId,x.Code}).IsUnique();
        model.Entity<Site>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
        return model;
    }
}
