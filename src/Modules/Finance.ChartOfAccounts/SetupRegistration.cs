using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed class FinanceChartOfAccountsModule;
public static class SetupRegistration
{
 public static IServiceCollection AddChartOfAccountsSetup(this IServiceCollection services)=>services
  .AddScoped<ChartSetupService>()
  .AddScoped<IOwnerExpectedProjectionBuilder,ChartExpectedProjectionBuilder>()
  .AddScoped<IOwnerActualProjectionReader,ChartActualProjectionReader>()
  .AddScoped<IFrozenReferenceExporter,ChartFrozenReferenceExporter>()
  .AddScoped<IFrozenDerivedReferenceExporter,ChartFrozenDerivedReferenceExporter>()
  .AddSingleton(new ProjectionHandlerRegistration(typeof(ChartCurrencyReferenceHandler),typeof(BootstrapReferenceChangedV1),"Finance.ChartOfAccounts",RebuildHandlerRole.Projection))
  .AddSingleton(new ProjectionHandlerRegistration(typeof(ChartScopeReferenceHandler),typeof(ScopeReferenceChangedV1),"Finance.ChartOfAccounts",RebuildHandlerRole.Projection));
 public static ModelBuilder AddChartOfAccountsSetupEntities(this ModelBuilder model)
 {
  ProjectionModel.ConfigureProjection(model.Entity<ChartCurrencyReference>(),"ChartCurrencyReferences");model.Entity<ChartCurrencyReference>().Property(x=>x.Code).HasMaxLength(50);
  ProjectionModel.ConfigureReceipt(model.Entity<ChartHandlerReceipt>(),"ChartSetupHandlerReceipts");model.Entity<ChartHandlerReceipt>().Property(x=>x.Handler).HasMaxLength(120);ProjectionModel.HasGenerationUniqueIndex(model.Entity<ChartHandlerReceipt>(),nameof(ChartHandlerReceipt.Handler),nameof(ChartHandlerReceipt.EventId));
  ProjectionModel.ConfigureProjection(model.Entity<ChartScopeReference>(),"ChartScopeReferences");model.Entity<ChartScopeReference>().Property(x=>x.Kind).HasMaxLength(30);
  model.Entity<Account>().Property(x=>x.Version).IsConcurrencyToken();model.Entity<Account>().Property(x=>x.AllowedRolesJson).IsRequired().HasDefaultValue("[]");
  model.Entity<AccountType>().Property(x=>x.Version).IsConcurrencyToken();model.Entity<AccountGroup>().Property(x=>x.Version).IsConcurrencyToken();
  return model;
 }
}
