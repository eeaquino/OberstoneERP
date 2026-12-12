using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.Engineering.Entities;

public class EngineeringChangeOrderConfiguration : IEntityTypeConfiguration<EngineeringChangeOrder>
{
    public void Configure(EntityTypeBuilder<EngineeringChangeOrder> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.Property(e => e.ECONumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.ECONumber }).IsUnique();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.ChangeType).HasConversion<int>().HasDefaultValue(ECOType.Revision);
        builder.Property(e => e.Status).HasConversion<int>().HasDefaultValue(ECOStatus.Draft);
        builder.Property(e => e.Priority).HasConversion<int>().HasDefaultValue(ECOPriority.Normal);
        builder.Property(e => e.Reason).HasMaxLength(1000);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(e => e.Lines).WithOne(l => l.ECO).HasForeignKey(l => l.ECOId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ECOLineConfiguration : IEntityTypeConfiguration<ECOLine>
{
    public void Configure(EntityTypeBuilder<ECOLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.ChangeDescription).HasMaxLength(1000);
        builder.Property(l => l.OldValue).HasMaxLength(500);
        builder.Property(l => l.NewValue).HasMaxLength(500);
        builder.Property(l => l.LineType).HasConversion<int>().HasDefaultValue(ECOLineType.BOMChange);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.ECO).WithMany(e => e.Lines).HasForeignKey(l => l.ECOId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class EngineeringChangeNoticeConfiguration : IEntityTypeConfiguration<EngineeringChangeNotice>
{
    public void Configure(EntityTypeBuilder<EngineeringChangeNotice> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(n => n.CompanyId).IsRequired();
        builder.Property(n => n.NoticeNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(n => new { n.CompanyId, n.NoticeNumber }).IsUnique();
        builder.Property(n => n.Summary).HasMaxLength(2000);
        builder.HasOne(n => n.Company).WithMany().HasForeignKey(n => n.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
