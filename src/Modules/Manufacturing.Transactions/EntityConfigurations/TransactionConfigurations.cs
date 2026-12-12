using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.Transactions.Entities;

namespace OberstoneERP.Modules.Manufacturing.Transactions.EntityConfigurations;

public class MaterialIssueConfiguration : IEntityTypeConfiguration<MaterialIssue>
{
    public void Configure(EntityTypeBuilder<MaterialIssue> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(mi => mi.CompanyId).IsRequired();
        builder.Property(mi => mi.SiteId);
        builder.Property(mi => mi.IssueNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(mi => new { mi.CompanyId, mi.IssueNumber }).IsUnique();
        builder.Property(mi => mi.WorkOrderId).IsRequired();
        builder.Property(mi => mi.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(mi => mi.IssueType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(mi => mi.IssueDate).IsRequired();
        builder.Property(mi => mi.FromWarehouseId);
        builder.Property(mi => mi.ToLocationId);
        builder.Property(mi => mi.IssuedBy);
        builder.Property(mi => mi.Notes).HasMaxLength(2000);
        builder.Property(mi => mi.IsPosted).HasDefaultValue(false);
        builder.Property(mi => mi.PostedAt);
        builder.Property(mi => mi.IsActive).HasDefaultValue(true);

        builder.HasOne(mi => mi.Tenant).WithMany().HasForeignKey(mi => mi.TenantId);
        builder.HasOne(mi => mi.Company).WithMany().HasForeignKey(mi => mi.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(mi => mi.Site).WithMany().HasForeignKey(mi => mi.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(mi => mi.WorkOrder).WithMany()
            .HasForeignKey(mi => mi.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MaterialIssueLineConfiguration : IEntityTypeConfiguration<MaterialIssueLine>
{
    public void Configure(EntityTypeBuilder<MaterialIssueLine> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(l => l.MaterialIssueId).IsRequired();
        builder.Property(l => l.WorkOrderComponentId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.HasIndex(l => new { l.MaterialIssueId, l.LineNumber }).IsUnique();
        builder.Property(l => l.Quantity).HasColumnType("decimal(18,6)");
        builder.Property(l => l.Uom).IsRequired().HasMaxLength(20).HasDefaultValue("EA");
        builder.Property(l => l.FromLocation).HasMaxLength(100);
        builder.Property(l => l.ToLocation).HasMaxLength(100);
        builder.Property(l => l.LotNumber).HasMaxLength(100);
        builder.Property(l => l.SerialNumber).HasMaxLength(100);
        builder.Property(l => l.UnitCost).HasColumnType("decimal(18,6)");
        builder.Property(l => l.ExtendedCost).HasColumnType("decimal(18,6)");

        builder.HasOne(l => l.Tenant).WithMany().HasForeignKey(l => l.TenantId);
        builder.HasOne(l => l.MaterialIssue).WithMany(mi => mi.IssueLines)
            .HasForeignKey(l => l.MaterialIssueId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class LaborTransactionConfiguration : IEntityTypeConfiguration<LaborTransaction>
{
    public void Configure(EntityTypeBuilder<LaborTransaction> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(lt => lt.CompanyId).IsRequired();
        builder.Property(lt => lt.SiteId);
        builder.Property(lt => lt.EmployeeId).IsRequired();
        builder.Property(lt => lt.WorkOrderId).IsRequired();
        builder.Property(lt => lt.WorkOrderOperationId);
        builder.Property(lt => lt.ResourceId);
        builder.Property(lt => lt.TransactionType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(lt => lt.TransactionDateTime).IsRequired();
        builder.Property(lt => lt.Hours).HasColumnType("decimal(10,4)").HasDefaultValue(0m);
        builder.Property(lt => lt.LaborRatePerHour).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(lt => lt.TotalLaborCost).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(lt => lt.QuantityCompleted).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(lt => lt.QuantityScrapped).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(lt => lt.ScrapReasonCode).HasMaxLength(50);
        builder.Property(lt => lt.IsPosted).HasDefaultValue(false);
        builder.Property(lt => lt.PostedAt);
        builder.Property(lt => lt.ActivityCode).HasMaxLength(50);
        builder.Property(lt => lt.Notes).HasMaxLength(1000);
        builder.Property(lt => lt.IsActive).HasDefaultValue(true);

        builder.HasOne(lt => lt.Tenant).WithMany().HasForeignKey(lt => lt.TenantId);
        builder.HasOne(lt => lt.Company).WithMany().HasForeignKey(lt => lt.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(lt => lt.Site).WithMany().HasForeignKey(lt => lt.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(lt => lt.WorkOrder).WithMany()
            .HasForeignKey(lt => lt.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(lt => lt.WorkOrderOperation).WithMany()
            .HasForeignKey(lt => lt.WorkOrderOperationId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(lt => lt.Resource).WithMany()
            .HasForeignKey(lt => lt.ResourceId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class TimeAndExpenseEntryConfiguration : IEntityTypeConfiguration<TimeAndExpenseEntry>
{
    public void Configure(EntityTypeBuilder<TimeAndExpenseEntry> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(te => te.CompanyId).IsRequired();
        builder.Property(te => te.SiteId);
        builder.Property(te => te.WorkOrderId).IsRequired();
        builder.Property(te => te.WorkOrderOperationId);
        builder.Property(te => te.EmployeeId).IsRequired();
        builder.Property(te => te.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(te => te.EntryDate).IsRequired();
        builder.Property(te => te.Hours).HasColumnType("decimal(10,4)").HasDefaultValue(0m);
        builder.Property(te => te.HourlyRate).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(te => te.TotalAmount).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(te => te.CostCenterId);
        builder.Property(te => te.GLAccountId);
        builder.Property(te => te.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(te => te.ApprovedBy);
        builder.Property(te => te.ApprovedAt);
        builder.Property(te => te.Description).HasMaxLength(500);
        builder.Property(te => te.IsPosted).HasDefaultValue(false);
        builder.Property(te => te.PostedAt);
        builder.Property(te => te.IsActive).HasDefaultValue(true);

        builder.HasOne(te => te.Tenant).WithMany().HasForeignKey(te => te.TenantId);
        builder.HasOne(te => te.Company).WithMany().HasForeignKey(te => te.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(te => te.Site).WithMany().HasForeignKey(te => te.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(te => te.WorkOrder).WithMany()
            .HasForeignKey(te => te.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(te => te.WorkOrderOperation).WithMany()
            .HasForeignKey(te => te.WorkOrderOperationId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class WorkOrderProgressConfiguration : IEntityTypeConfiguration<WorkOrderProgress>
{
    public void Configure(EntityTypeBuilder<WorkOrderProgress> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.WorkOrderId).IsRequired();
        builder.Property(p => p.WorkOrderOperationId);
        builder.Property(p => p.TransactionDateTime).IsRequired();
        builder.Property(p => p.ReportedBy).IsRequired();
        builder.Property(p => p.TransactionType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.GoodQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(p => p.ScrapQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(p => p.ScrapReasonCode).HasMaxLength(50);
        builder.Property(p => p.LotNumber).HasMaxLength(100);
        builder.Property(p => p.IsPosted).HasDefaultValue(false);
        builder.Property(p => p.PostedAt);
        builder.Property(p => p.Notes).HasMaxLength(1000);
        builder.Property(p => p.IsActive).HasDefaultValue(true);

        builder.HasOne(p => p.Tenant).WithMany().HasForeignKey(p => p.TenantId);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.WorkOrder).WithMany()
            .HasForeignKey(p => p.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.WorkOrderOperation).WithMany()
            .HasForeignKey(p => p.WorkOrderOperationId).OnDelete(DeleteBehavior.SetNull);
    }
}
