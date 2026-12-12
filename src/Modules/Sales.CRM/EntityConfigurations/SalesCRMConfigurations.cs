using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.CRM.Entities;

public class CustomerCRMConfiguration : IEntityTypeConfiguration<CustomerCRM>
{
    public void Configure(EntityTypeBuilder<CustomerCRM> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CustomerId).IsRequired();
        builder.HasIndex(c => new { c.CustomerId }).IsUnique();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.Industry).HasMaxLength(200);
        builder.Property(c => c.SICCode).HasMaxLength(20);
        builder.Property(c => c.NAICSCode).HasMaxLength(10);
        builder.Property(c => c.AnnualRevenue).HasMaxLength(100);
        builder.Property(c => c.EmployeeCount).HasMaxLength(100);
        builder.Property(c => c.LeadSource).HasMaxLength(100);
        builder.Property(c => c.LifecycleStage).HasConversion<int>().HasDefaultValue(CustomerLifecycleStage.Active);
        builder.Property(c => c.CustomerTier).HasMaxLength(50);
        builder.Property(c => c.LifetimeValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.YearToDateSales).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.PriorYearSales).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.AverageDaysToPay).HasColumnType("decimal(8,2)");
        builder.Property(c => c.SatisfactionRating).HasMaxLength(50);
        builder.Property(c => c.ContractReference).HasMaxLength(100);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.HasOne(c => c.Customer).WithOne().HasForeignKey<CustomerCRM>(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerContactConfiguration : IEntityTypeConfiguration<CustomerContact>
{
    public void Configure(EntityTypeBuilder<CustomerContact> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CustomerId).IsRequired();
        builder.HasIndex(c => c.CustomerId);
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Title).HasMaxLength(150);
        builder.Property(c => c.Department).HasMaxLength(150);
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Mobile).HasMaxLength(50);
        builder.Property(c => c.Notes).HasMaxLength(500);
        builder.HasOne(c => c.Customer).WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ContactType).WithMany().HasForeignKey(c => c.ContactTypeId).OnDelete(DeleteBehavior.SetNull);
    }
}
