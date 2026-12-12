using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.Calibration.Entities;

public class MeasuringEquipmentConfiguration : IEntityTypeConfiguration<MeasuringEquipment>
{
    public void Configure(EntityTypeBuilder<MeasuringEquipment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.SerialNumber).HasMaxLength(100);
        builder.Property(e => e.EquipmentType).HasMaxLength(100);
        builder.Property(e => e.Location).HasMaxLength(200);
        builder.Property(e => e.Manufacturer).HasMaxLength(200);
        builder.Property(e => e.RangeMin).HasColumnType("decimal(19,4)");
        builder.Property(e => e.RangeMax).HasColumnType("decimal(19,4)");
        builder.Property(e => e.Accuracy).HasMaxLength(50);
        builder.Property(e => e.Status).HasConversion<int>().HasDefaultValue(EquipmentStatus.Active);
        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(e => e.CalibrationRecords).WithOne(r => r.MeasuringEquipment).HasForeignKey(r => r.MeasuringEquipmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CalibrationRecordConfiguration : IEntityTypeConfiguration<CalibrationRecord>
{
    public void Configure(EntityTypeBuilder<CalibrationRecord> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.CalibratedBy).HasMaxLength(200);
        builder.Property(r => r.CertificateNumber).HasMaxLength(100);
        builder.Property(r => r.Result).HasConversion<int>().HasDefaultValue(CalibrationResult.Pass);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.Property(r => r.StandardUsed).HasMaxLength(200);
        builder.Property(r => r.MeasuredValue).HasColumnType("decimal(19,4)");
        builder.Property(r => r.Deviation).HasColumnType("decimal(19,4)");
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.MeasuringEquipment).WithMany(e => e.CalibrationRecords).HasForeignKey(r => r.MeasuringEquipmentId).OnDelete(DeleteBehavior.Cascade);
    }
}
