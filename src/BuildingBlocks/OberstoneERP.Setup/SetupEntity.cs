using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OberstoneERP.Setup;

/// <summary>Module-owned setup or reference-projection row; not an existing master entity.</summary>
public abstract class SetupEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ModifiedAt { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid ModifiedBy { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class SetupModel
{
    /// <summary>
    /// Provider-neutral mapping. Ids and versions are application assigned; the host configures
    /// provider GUID storage. No filters hide inactive historical selections or projections.
    /// Module configurations add business indexes and constraints.
    /// </summary>
    public static void Configure<T>(EntityTypeBuilder<T> builder, string tableName) where T : SetupEntity
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        builder.ToTable(tableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.CompanyId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.CompanyId });
        builder.Property(x => x.Version).IsRequired().IsConcurrencyToken().ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ModifiedAt).IsRequired();
        builder.Property(x => x.CreatedBy).IsRequired();
        builder.Property(x => x.ModifiedBy).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
    }
}
