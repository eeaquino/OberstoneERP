using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public static class EngineeringSetupRegistration
{
 public static IServiceCollection AddEngineeringSetup(this IServiceCollection services){EngineeringProjectionHandlers.Register(services);services.AddScoped<EngineeringSetupService>().AddScoped<IFrozenReferenceExporter,EngineeringFrozenReferenceExporter>().AddScoped<IFrozenDerivedReferenceExporter,EngineeringFrozenDerivedReferenceExporter>().AddScoped<IOwnerExpectedProjectionBuilder,EngineeringExpectedProjectionBuilder>().AddScoped<IOwnerActualProjectionReader,EngineeringActualProjectionReader>();return services;}
 public static ModelBuilder AddEngineeringSetupEntities(this ModelBuilder b)
 {
  SetupModel.Configure(b.Entity<ManufacturingMethod>(),"EngineeringManufacturingMethod");b.Entity<ManufacturingMethod>().Property(x=>x.Code).HasMaxLength(50);b.Entity<ManufacturingMethod>().Property(x=>x.Name).HasMaxLength(200);b.Entity<ManufacturingMethod>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
  SetupModel.Configure(b.Entity<ManufacturingMethodVersion>(),"EngineeringManufacturingMethodVersion");b.Entity<ManufacturingMethodVersion>().Property(x=>x.VersionCode).HasMaxLength(50);b.Entity<ManufacturingMethodVersion>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.PartId,x.RevisionId,x.SiteId,x.Status});b.Entity<ManufacturingMethodVersion>().Property(x=>x.MinimumQuantity).HasPrecision(20,6);b.Entity<ManufacturingMethodVersion>().Property(x=>x.MaximumQuantity).HasPrecision(20,6);b.Entity<ManufacturingMethodVersion>().HasIndex(x=>new{x.MethodId,x.VersionCode}).IsUnique();b.Entity<ManufacturingMethodVersion>().HasOne<ManufacturingMethod>().WithMany().HasForeignKey(x=>x.MethodId).OnDelete(DeleteBehavior.Restrict);
  ProjectionModel.ConfigureProjection(b.Entity<EngineeringReference>(),"EngineeringReference");ProjectionModel.HasGenerationUniqueIndex(b.Entity<EngineeringReference>(),nameof(EngineeringReference.Kind),nameof(EngineeringReference.Id));b.Entity<EngineeringReference>().Property(x=>x.Kind).HasMaxLength(40);
  SetupModel.Configure(b.Entity<EngineeringOperation>(),"EngineeringOperation");b.Entity<EngineeringOperation>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.CorrelationId}).IsUnique();
  SetupModel.Configure(b.Entity<EngineeringSelectionGuard>(),"EngineeringSelectionGuard");b.Entity<EngineeringSelectionGuard>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.PartId}).IsUnique();
  ProjectionModel.ConfigureReceipt(b.Entity<EngineeringProjectionReceipt>(),"EngineeringProjectionReceipt");b.Entity<EngineeringProjectionReceipt>().Property(x=>x.Handler).HasMaxLength(100);ProjectionModel.HasGenerationUniqueIndex(b.Entity<EngineeringProjectionReceipt>(),nameof(EngineeringProjectionReceipt.EventId),nameof(EngineeringProjectionReceipt.Handler));
  SetupModel.Configure(b.Entity<EngineeringReceipt>(),"EngineeringReceipt");b.Entity<EngineeringReceipt>().Property(x=>x.Handler).HasMaxLength(100);b.Entity<EngineeringReceipt>().HasIndex(x=>new{x.EventId,x.Handler}).IsUnique();
  SetupModel.Configure(b.Entity<EngineeringChange>(),"EngineeringChange");b.Entity<EngineeringChange>().Property(x=>x.Code).HasMaxLength(50);b.Entity<EngineeringChange>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();
  SetupModel.Configure(b.Entity<EngineeringChangeAuthority>(),"EngineeringChangeAuthority");b.Entity<EngineeringChangeAuthority>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.ChangeId,x.CorrelationId,x.RequestVersion}).IsUnique();
  SetupModel.Configure(b.Entity<EngineeringChangeExecution>(),"EngineeringChangeExecution");b.Entity<EngineeringChangeExecution>().Property(x=>x.CommandDigest).HasMaxLength(64);b.Entity<EngineeringChangeExecution>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.ChangeId,x.CorrelationId,x.LineId}).IsUnique();b.Entity<EngineeringChangeExecution>().HasIndex(x=>x.TargetOperationId);
  SetupModel.Configure(b.Entity<EngineeringNotice>(),"EngineeringNotice");b.Entity<EngineeringNotice>().Property(x=>x.Code).HasMaxLength(50);b.Entity<EngineeringNotice>().HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();return b;
 }
}
