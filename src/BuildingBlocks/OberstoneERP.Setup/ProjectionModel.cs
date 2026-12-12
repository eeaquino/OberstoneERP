using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OberstoneERP.Setup;

public static class ProjectionModel
{
    public static void ConfigureProjection<T>(EntityTypeBuilder<T> builder, string tableName) where T : ProjectionEntity
    {
        SetupModel.Configure(builder, tableName);
        builder.HasKey(x => new { x.TenantId, x.CompanyId, x.GenerationId, x.Id });
        builder.Property(x => x.GenerationId).IsRequired().ValueGeneratedNever().HasDefaultValue(ProjectionGenerations.Legacy);
        builder.HasIndex(x => new { x.TenantId, x.CompanyId, x.GenerationId });
    }
    public static void ConfigureReceipt<T>(EntityTypeBuilder<T> builder, string tableName) where T : ProjectionReceiptEntity =>
        ConfigureProjection(builder, tableName);

    /// <summary>Only projection business uniqueness changes: ordinary master indexes remain untouched.</summary>
    public static IndexBuilder<T> HasGenerationUniqueIndex<T>(EntityTypeBuilder<T> builder, params string[] properties)
        where T : ProjectionEntity
    {
        if (properties.Length == 0 || properties.Any(string.IsNullOrWhiteSpace) ||
            properties.Intersect(new[] { nameof(ProjectionEntity.TenantId), nameof(ProjectionEntity.CompanyId), nameof(ProjectionEntity.GenerationId) }).Any())
            throw new ArgumentException("Provide only the projection's non-scope key properties.", nameof(properties));
        return builder.HasIndex(new[] { nameof(ProjectionEntity.TenantId), nameof(ProjectionEntity.CompanyId), nameof(ProjectionEntity.GenerationId) }
            .Concat(properties).ToArray()).IsUnique();
    }
}
