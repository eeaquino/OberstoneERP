using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;
public sealed class BillOfMaterialsModule { }
public static class BillOfMaterialsSetupRegistration
{
 public static IServiceCollection AddBillOfMaterialsSetup(this IServiceCollection services) => BomProjectionHandlers.Register(services).AddScoped<BomService>().AddScoped<IFrozenReferenceExporter, BomFrozenReferenceExporter>()
  .AddScoped<IOwnerExpectedProjectionBuilder, BomExpectedProjectionBuilder>()
  .AddScoped<IOwnerActualProjectionReader, BomActualProjectionReader>();
 public static ModelBuilder AddBillOfMaterialsSetupEntities(this ModelBuilder model)
 {
  var b=model.Entity<BomReference>();ProjectionModel.ConfigureProjection(b,"ManufacturingBomReferences");
  b.Property(x=>x.Kind).HasMaxLength(30);b.Property(x=>x.Code).HasMaxLength(100);b.Property(x=>x.Name).HasMaxLength(200);
  b.Property(x=>x.Status).HasMaxLength(30);b.Property(x=>x.RevisionControl).HasMaxLength(30);b.Property(x=>x.ItemType).HasMaxLength(30);b.Property(x=>x.SerialTracking).HasMaxLength(40);
  b.Property(x=>x.Factor).HasPrecision(28,12);ProjectionModel.HasGenerationUniqueIndex(b,nameof(BomReference.Kind),nameof(BomReference.Id));
  var o=model.Entity<BomReleaseOperation>();SetupModel.Configure(o,"ManufacturingBomReleaseOperations");o.Property(x=>x.Status).HasMaxLength(30);o.HasIndex(x=>new{x.TenantId,x.CompanyId,x.BomVersionId});
  o.Property(x=>x.Action).HasMaxLength(20);o.Property(x=>x.Reason).HasMaxLength(1000);
  var r=model.Entity<BomChangeExecutionReceipt>();SetupModel.Configure(r,"ManufacturingBomChangeExecutionReceipts");r.Property(x=>x.Action).HasMaxLength(20);r.Property(x=>x.Status).HasMaxLength(30);r.Property(x=>x.ApprovedPayloadDigest).HasMaxLength(64);r.Property(x=>x.CommandDigest).HasMaxLength(64);r.Property(x=>x.AuthorityDigest).HasMaxLength(64);r.Property(x=>x.ErrorCode).HasMaxLength(100);r.Property(x=>x.Message).HasMaxLength(1000);r.HasIndex(x=>new{x.TenantId,x.CompanyId,x.ChangeId,x.EngineeringOperationId,x.LineId}).IsUnique();
  return model;
 }
}
