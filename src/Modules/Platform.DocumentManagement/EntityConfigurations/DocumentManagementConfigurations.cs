using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.DocumentManagement.Entities;

public class DocumentTypeConfiguration : IEntityTypeConfiguration<DocumentType>
{
    public void Configure(EntityTypeBuilder<DocumentType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.AllowedExtensions).HasMaxLength(500);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.Property(d => d.DocumentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.DocumentNumber }).IsUnique();
        builder.Property(d => d.FileName).IsRequired().HasMaxLength(500);
        builder.Property(d => d.Title).HasMaxLength(500);
        builder.Property(d => d.ContentType).IsRequired().HasMaxLength(100);
        builder.Property(d => d.StoragePath).IsRequired().HasMaxLength(1000);
        builder.Property(d => d.EntityType).HasMaxLength(100);
        builder.Property(d => d.Tags).HasMaxLength(500);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.DocumentType).WithMany().HasForeignKey(d => d.DocumentTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Versions).WithOne(v => v.Document).HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DocumentVersionConfiguration : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => new { v.DocumentId, v.VersionNumber }).IsUnique();
        builder.Property(v => v.FileName).IsRequired().HasMaxLength(500);
        builder.Property(v => v.StoragePath).IsRequired().HasMaxLength(1000);
        builder.Property(v => v.ChangeNotes).HasMaxLength(1000);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Document).WithMany(d => d.Versions).HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}
