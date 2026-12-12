using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Common.Entities;

public class ContactTypeConfiguration : IEntityTypeConfiguration<ContactType>
{
    public void Configure(EntityTypeBuilder<ContactType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(ct => ct.CompanyId).IsRequired();
        builder.HasIndex(ct => ct.CompanyId);
        builder.Property(ct => ct.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(ct => new { ct.CompanyId, ct.Code }).IsUnique();
        builder.Property(ct => ct.Name).IsRequired().HasMaxLength(200);
        builder.Property(ct => ct.Description).HasMaxLength(500);
        builder.Property(ct => ct.IsForVendors).HasDefaultValue(true);
        builder.Property(ct => ct.IsForCustomers).HasDefaultValue(true);
        builder.Property(ct => ct.IsSystem).HasDefaultValue(false);
        builder.Property(ct => ct.IsActive).HasDefaultValue(true);
        builder.Property(ct => ct.SortOrder).HasDefaultValue(0);
        builder.HasOne(ct => ct.Company).WithMany().HasForeignKey(ct => ct.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
