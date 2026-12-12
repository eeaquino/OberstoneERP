using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing;
public static class SetupRegistration
{
 public static IServiceCollection AddRoutingSetup(this IServiceCollection services)=>RoutingProjectionHandlers.Register(services).AddScoped<RoutingService>().AddScoped<RoutingReferenceWriter>().AddScoped<IOwnerExpectedProjectionBuilder,RoutingExpectedProjectionBuilder>().AddScoped<IOwnerActualProjectionReader,RoutingActualProjectionReader>().AddScoped<IFrozenReferenceExporter, RoutingFrozenReferenceExporter>();
 public static ModelBuilder AddRoutingSetupEntities(this ModelBuilder model){model.ApplyConfigurationsFromAssembly(typeof(RoutingModule).Assembly);ProjectionModel.ConfigureProjection(model.Entity<RoutingReference>(),"RoutingReferences");model.Entity<RoutingReference>().Property(x=>x.Owner).HasMaxLength(30);model.Entity<RoutingReference>().Property(x=>x.Kind).HasMaxLength(40);ProjectionModel.HasGenerationUniqueIndex(model.Entity<RoutingReference>(),nameof(RoutingReference.Owner),nameof(RoutingReference.Kind),nameof(RoutingReference.SourceId));SetupModel.Configure(model.Entity<RoutingChangeReceipt>(),"RoutingChangeReceipts");model.Entity<RoutingChangeReceipt>().Property(x=>x.CommandDigest).HasMaxLength(64);model.Entity<RoutingChangeReceipt>().Property(x=>x.AuthorityDigest).HasMaxLength(64);model.Entity<RoutingChangeReceipt>().Property(x=>x.ApprovedPayloadDigest).HasMaxLength(64);model.Entity<RoutingChangeReceipt>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.ChangeId,x.ApprovedChangeVersion,x.LineId}).IsUnique();return model;}
}
