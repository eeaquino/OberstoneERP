using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;

namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.EntityConfigurations;

public class BillOfMaterialConfiguration : IEntityTypeConfiguration<BillOfMaterial>
{
    public void Configure(EntityTypeBuilder<BillOfMaterial> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(b => b.CompanyId).IsRequired();
        builder.Property(b => b.SiteId);
        builder.Property(b => b.AssemblyItemId).IsRequired();
        builder.Property(b => b.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(b => new { b.TenantId, b.CompanyId, b.Code, b.VersionLabel }).IsUnique();
        builder.HasIndex(b => new { b.TenantId, b.CompanyId, b.BomFamilyId, b.VersionLabel }).IsUnique();
        builder.Property(b => b.Name).IsRequired().HasMaxLength(200);
        builder.Property(b => b.Description).HasMaxLength(500);
        builder.Property(b => b.BOMType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.VersionLabel).HasColumnName("VersionLabel").IsRequired().HasMaxLength(20);
        builder.Property(b => b.Version).IsConcurrencyToken();
        builder.Property(b => b.ReleasedSnapshotJson);
        builder.Property(b => b.ReleasedSourceVersionsJson);
        builder.Property(b => b.ReleasedSourceVersion);
        builder.Property(b => b.ReleasedEventJson);
        builder.Property(b => b.ApprovedBy);
        builder.Property(b => b.ApprovedAt);
        builder.Property(b => b.EffectiveFrom).IsRequired();
        builder.Property(b => b.EffectiveTo);
        builder.Property(b => b.BaseQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(1m);
        builder.Property(b => b.BaseUom).IsRequired().HasMaxLength(20).HasDefaultValue("EA");
        builder.Property(b => b.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.IsPrimary).HasDefaultValue(false);
        builder.Property(b => b.YieldPercentage).HasColumnType("decimal(5,3)").HasDefaultValue(1.0m);
        builder.Property(b => b.IsActive).HasDefaultValue(true);

        // Company/site are opaque IDs validated using BOM-owned reference projections.
    }
}

public class BOMComponentConfiguration : IEntityTypeConfiguration<BOMComponent>
{
    public void Configure(EntityTypeBuilder<BOMComponent> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(c => c.BillOfMaterialId).IsRequired();
        builder.Property(c => c.ComponentItemId).IsRequired();
        builder.Property(c => c.LineNumber).IsRequired();
        builder.HasIndex(c => new { c.BillOfMaterialId, c.LineNumber }).IsUnique();
        builder.Property(c => c.QuantityPerAssembly).HasColumnType("decimal(18,6)");
        builder.Property(c => c.Uom).IsRequired().HasMaxLength(20).HasDefaultValue("EA");
        builder.Property(c => c.ScrapPercentage).HasColumnType("decimal(5,3)").HasDefaultValue(0m);
        builder.Property(c => c.ComponentType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.OperationSequence);
        builder.Property(c => c.ReferenceDesignator).HasMaxLength(200);
        builder.Property(c => c.Comment).HasMaxLength(500);
        builder.Property(c => c.IsBackflush).HasDefaultValue(false);
        builder.Property(c => c.IsVariableQuantity).HasDefaultValue(false);
        builder.Property(c => c.SubAssemblyBOMId);
        builder.Property(c => c.FixedScrapQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);

        builder.Property(c => c.RevisionPolicy).HasMaxLength(30);
        builder.HasOne(c => c.BillOfMaterial).WithMany(b => b.Components)
            .HasForeignKey(c => c.BillOfMaterialId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.SubAssemblyBOM).WithMany()
            .HasForeignKey(c => c.SubAssemblyBOMId).OnDelete(DeleteBehavior.NoAction);
    }
}

public class BOMAlternateComponentConfiguration : IEntityTypeConfiguration<BOMAlternateComponent>
{
    public void Configure(EntityTypeBuilder<BOMAlternateComponent> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(a => a.BOMComponentId).IsRequired();
        builder.Property(a => a.AlternateItemId).IsRequired();
        builder.HasIndex(a => new { a.BOMComponentId, a.AlternateItemId }).IsUnique();
        builder.Property(a => a.Priority).HasDefaultValue(0);
        builder.Property(a => a.ConversionFactor).HasColumnType("decimal(18,6)").HasDefaultValue(1m);
        builder.Property(a => a.MaxSubstitutionPercentage).HasColumnType("decimal(5,3)").HasDefaultValue(1.0m);
        builder.Property(a => a.IsAutoSubstitute).HasDefaultValue(false);
        builder.Property(a => a.EffectiveFrom).IsRequired();
        builder.Property(a => a.EffectiveTo);


        builder.HasOne(a => a.BOMComponent).WithMany()
            .HasForeignKey(a => a.BOMComponentId).OnDelete(DeleteBehavior.Cascade);
    }
}
