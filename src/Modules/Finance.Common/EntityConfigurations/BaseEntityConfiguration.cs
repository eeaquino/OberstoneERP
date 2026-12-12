using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.ValueGeneration;

/// <summary>
/// Helper extension methods for configuring base entity properties shared across all entities.
/// Also provides ConfigureSequentialGuid for entities that do not inherit from
/// BaseEntity but still need sequential GUID generation (e.g. Tenant, AuditLog).
/// </summary>
public static class BaseEntityConfigurationExtensions
{
    /// <summary>
    /// Applies the sequential UUID v7 generator and optionally the database column type hint
    /// to any Guid property. Use this for entities that do not inherit from BaseEntity
    /// but still need sequential GUID generation (e.g. Tenant, AuditLog).
    /// </summary>
    public static PropertyBuilder<Guid> ConfigureSequentialGuid(
        this PropertyBuilder<Guid> property)
    {
        property.HasValueGenerator((_, _) => SequentialGuidGenerator.Instance);
        if (EntityGuidConfiguration.ColumnType is { } columnType)
        {
            property.HasColumnType(columnType);
        }
        return property;
    }

    public static void ConfigureBaseEntity<T>(this EntityTypeBuilder<T> builder) where T : BaseEntity
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .ValueGeneratedOnAdd()
            .ConfigureSequentialGuid();

        // Legacy definitions sometimes use Version as a business label/int, hiding BaseEntity.Version.
        // Preserve that data while giving those records a distinct application concurrency column.
        var declaredVersion = typeof(T).GetProperty(nameof(BaseEntity.Version),
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
        if (declaredVersion is null || declaredVersion.PropertyType == typeof(long))
            builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
        else
            builder.Property<long>("ConcurrencyVersion").IsConcurrencyToken().HasDefaultValue(1L);
        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.CreatedBy).IsRequired();
        builder.Property(e => e.IsDeleted).HasDefaultValue(false);
        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd().ConfigureSequentialGuid();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => t.Code).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.LegalName).HasMaxLength(300);
        builder.Property(t => t.Email).HasMaxLength(256);
        builder.Property(t => t.Phone).HasMaxLength(50);
        builder.Property(t => t.TimeZoneId).HasMaxLength(50).HasDefaultValue("UTC");
        builder.Property(t => t.Locale).HasMaxLength(10).HasDefaultValue("en-US");
        builder.Property(t => t.IsActive).HasDefaultValue(true);
    }
}

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.LegalName).HasMaxLength(300);
        builder.Property(c => c.TaxId).HasMaxLength(50);
        builder.Property(c => c.RegistrationNumber).HasMaxLength(100);
        builder.Property(c => c.AddressLine1).HasMaxLength(200);
        builder.Property(c => c.AddressLine2).HasMaxLength(200);
        builder.Property(c => c.City).HasMaxLength(100);
        builder.Property(c => c.StateProvince).HasMaxLength(100);
        builder.Property(c => c.PostalCode).HasMaxLength(20);
        builder.Property(c => c.CountryCode).HasMaxLength(2);
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Website).HasMaxLength(256);
        builder.Property(c => c.FiscalYearStartMonth).IsRequired();
        builder.Property(c => c.FiscalYearStartDay).IsRequired();
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Tenant).WithMany(t => t.Companies).HasForeignKey(c => c.TenantId);
        builder.HasOne(c => c.DefaultCurrency).WithMany().HasForeignKey(c => c.DefaultCurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.Code).IsRequired().HasMaxLength(3);
        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
        builder.Property(c => c.Symbol).HasMaxLength(10);
        builder.HasOne(c => c.Tenant).WithMany(t => t.Currencies).HasForeignKey(c => c.TenantId);
    }
}

public class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.Rate).HasColumnType("decimal(19,8)").IsRequired();
        builder.HasOne(r => r.FromCurrency).WithMany(c => c.ExchangeRatesFrom)
            .HasForeignKey(r => r.FromCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ToCurrency).WithMany(c => c.ExchangeRatesTo)
            .HasForeignKey(r => r.ToCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.FromCurrencyId, r.ToCurrencyId, r.EffectiveDate });
    }
}

public class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.AddressLine1).HasMaxLength(200);
        builder.Property(s => s.AddressLine2).HasMaxLength(200);
        builder.Property(s => s.City).HasMaxLength(100);
        builder.Property(s => s.StateProvince).HasMaxLength(100);
        builder.Property(s => s.PostalCode).HasMaxLength(20);
        builder.Property(s => s.CountryCode).HasMaxLength(2);
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.HasOne(s => s.Tenant).WithMany(t => t.Sites).HasForeignKey(s => s.TenantId);
        builder.HasOne(s => s.Company).WithMany(c => c.Sites).HasForeignKey(s => s.CompanyId);
    }
}

public class PaymentTermsConfiguration : IEntityTypeConfiguration<PaymentTerms>
{
    public void Configure(EntityTypeBuilder<PaymentTerms> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(pt => pt.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(pt => new { pt.CompanyId, pt.Code }).IsUnique();
        builder.Property(pt => pt.Name).IsRequired().HasMaxLength(200);
        builder.Property(pt => pt.Description).HasMaxLength(500);
        builder.Property(pt => pt.DueDays).IsRequired();
        builder.Property(pt => pt.DiscountPercentage).HasColumnType("decimal(5,2)");
        builder.Property(pt => pt.DiscountDays);
        builder.Property(pt => pt.IsActive).HasDefaultValue(true);
        builder.HasOne(pt => pt.Tenant).WithMany().HasForeignKey(pt => pt.TenantId);
        builder.HasOne(pt => pt.Company).WithMany().HasForeignKey(pt => pt.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd().ConfigureSequentialGuid();
        builder.Property(a => a.EntityType).IsRequired().HasMaxLength(200);
        builder.Property(a => a.EntityId).IsRequired();
        builder.Property(a => a.Action).HasConversion<int>().IsRequired();
        builder.Property(a => a.ChangedAt).IsRequired();
        // Retain historical audit records and avoid Tenant -> Company -> AuditLog cascade paths.
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.NoAction);
    }
}

public class DocumentAttachmentConfiguration : IEntityTypeConfiguration<DocumentAttachment>
{
    public void Configure(EntityTypeBuilder<DocumentAttachment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.FileName).IsRequired().HasMaxLength(255);
        builder.Property(a => a.ContentType).HasMaxLength(100);
        builder.Property(a => a.FileSize).IsRequired();
        // Retain documents until explicit cleanup; avoid Tenant -> Company -> attachment cascade paths.
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.NoAction);
    }
}

public class DocumentNoteConfiguration : IEntityTypeConfiguration<DocumentNote>
{
    public void Configure(EntityTypeBuilder<DocumentNote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(n => n.NoteText).IsRequired().HasMaxLength(4000);
        builder.Property(n => n.Visibility).HasConversion<int>().HasDefaultValue(NoteVisibility.Internal);
        builder.Property(n => n.IsPinned).HasDefaultValue(false);
    }
}

public class DocumentTagConfiguration : IEntityTypeConfiguration<DocumentTag>
{
    public void Configure(EntityTypeBuilder<DocumentTag> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(t => new { t.TenantId, t.Name }).IsUnique();
    }
}

public class DocumentTagAssignmentConfiguration : IEntityTypeConfiguration<DocumentTagAssignment>
{
    public void Configure(EntityTypeBuilder<DocumentTagAssignment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.HasOne(a => a.DocumentTag).WithMany(t => t.Assignments)
            .HasForeignKey(a => a.DocumentTagId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class FinancialReportDefinitionConfiguration : IEntityTypeConfiguration<FinancialReportDefinition>
{
    public void Configure(EntityTypeBuilder<FinancialReportDefinition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ReportType).IsRequired().HasMaxLength(50);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
    }
}

public class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Subject).HasMaxLength(500);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
    }
}
