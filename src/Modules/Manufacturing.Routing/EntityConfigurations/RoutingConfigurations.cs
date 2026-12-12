using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
namespace OberstoneERP.Modules.Manufacturing.Routing.EntityConfigurations;
public class RoutingHeaderConfiguration:IEntityTypeConfiguration<RoutingHeader>
{
 public void Configure(EntityTypeBuilder<RoutingHeader> b){SetupModel.Configure(b,"RoutingHeaders");b.Property(x=>x.Code).HasMaxLength(50);b.Property(x=>x.Name).HasMaxLength(200);b.Property(x=>x.RoutingVersion).HasMaxLength(20);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code,x.RoutingVersion}).IsUnique();b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.RoutingFamilyId,x.RoutingVersion}).IsUnique();b.Property(x=>x.Status).HasConversion<string>();b.Property(x=>x.MinimumLotSize).HasPrecision(18,6);b.Property(x=>x.MaximumLotSize).HasPrecision(18,6);}
}
public class RoutingOperationConfiguration:IEntityTypeConfiguration<RoutingOperation>
{
 public void Configure(EntityTypeBuilder<RoutingOperation> b){SetupModel.Configure(b,"RoutingOperations");b.Property(x=>x.Code).HasMaxLength(50);b.Property(x=>x.Name).HasMaxLength(200);b.HasIndex(x=>new{x.RoutingHeaderId,x.OperationSequence}).IsUnique();b.HasIndex(x=>new{x.RoutingHeaderId,x.StableOperationId}).IsUnique();b.HasOne(x=>x.RoutingHeader).WithMany(x=>x.Operations).HasForeignKey(x=>x.RoutingHeaderId).OnDelete(DeleteBehavior.Cascade);foreach(var p in typeof(RoutingOperation).GetProperties().Where(x=>x.PropertyType==typeof(decimal)||x.PropertyType==typeof(decimal?)))b.Property(p.Name).HasPrecision(18,6);}
}
public class OperationCapabilityRequirementConfiguration:IEntityTypeConfiguration<OperationCapabilityRequirement>
{
 public void Configure(EntityTypeBuilder<OperationCapabilityRequirement> b){SetupModel.Configure(b,"OperationCapabilityRequirements");b.HasIndex(x=>new{x.RoutingOperationId,x.CapabilityId}).IsUnique();b.Property(x=>x.MinimumProficiency).HasPrecision(6,5);b.HasOne(x=>x.RoutingOperation).WithMany(x=>x.CapabilityRequirements).HasForeignKey(x=>x.RoutingOperationId).OnDelete(DeleteBehavior.Cascade);}
}
