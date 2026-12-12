using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;
public sealed class FinanceControllingModule;
public static class ControllingSetupRegistration
{
 public static IServiceCollection AddControllingSetup(this IServiceCollection services) => services
  .AddScoped<DimensionService>()
  .AddScoped<IFrozenReferenceExporter, ControllingFrozenReferenceExporter>()
  .AddScoped<IFrozenDerivedReferenceExporter, ControllingFrozenDerivedReferenceExporter>()
  .AddScoped<IOwnerExpectedProjectionBuilder, ControllingExpectedProjectionBuilder>()
  .AddScoped<IOwnerActualProjectionReader, ControllingActualProjectionReader>()
   .AddSingleton(new ProjectionHandlerRegistration(typeof(ControllingCurrencyReferenceHandler),typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1),"Finance.Controlling",RebuildHandlerRole.Projection))
   .AddSingleton(new ProjectionHandlerRegistration(typeof(ControllingScopeReferenceHandler),typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1),"Finance.Controlling",RebuildHandlerRole.Projection));
 public static ModelBuilder AddControllingSetupEntities(this ModelBuilder model)
 {
  model.ApplyConfigurationsFromAssembly(typeof(FinanceControllingModule).Assembly);
  ProjectionModel.ConfigureProjection(model.Entity<ControllingReference>(),"ControllingReferences");
  model.Entity<ControllingReference>().Property(x=>x.Kind).HasMaxLength(20);
  ProjectionModel.ConfigureReceipt(model.Entity<ControllingReceipt>(),"ControllingReceipts");
  model.Entity<ControllingReceipt>().Property(x=>x.Handler).HasMaxLength(100);
  ProjectionModel.HasGenerationUniqueIndex(model.Entity<ControllingReceipt>(),nameof(ControllingReceipt.Handler),nameof(ControllingReceipt.EventId));
  return model;
 }
}
