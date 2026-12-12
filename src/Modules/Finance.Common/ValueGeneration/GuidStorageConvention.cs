using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OberstoneERP.Modules.Finance.Common.ValueGeneration;

/// <summary>
/// Applies the global <see cref="EntityGuidConfiguration.ColumnType"/> to every
/// <see cref="Guid"/> property in the model when a non-null column type has been set.
///
/// <para>
/// This convention ensures that <b>foreign key</b> Guid columns use the same storage
/// type as primary keys.  Without it, databases that lack a native UUID type (MySQL,
/// MariaDB, SQLite, Oracle) would store primary keys as <c>char(36)</c> while leaving
/// foreign keys as the provider's default, causing type mismatches and broken joins.
/// </para>
///
/// <para>
/// Usage (automatic — no manual call required):
/// <code>
/// // In Program.cs, before building the app:
/// EntityGuidConfiguration.ColumnType = "char(36)";   // MySQL / MariaDB
/// // or
/// EntityGuidConfiguration.ColumnType = "TEXT";       // SQLite
/// // or
/// EntityGuidConfiguration.ColumnType = null;         // SQL Server / PostgreSQL (native)
/// </code>
/// </para>
/// </summary>
public static class GuidStorageConventionExtensions
{
    /// <summary>
    /// Registers the GUID column-type convention on the model builder.
    /// Call this from <c>DbContext.ConfigureConventions</c>.
    /// </summary>
    public static ModelConfigurationBuilder ApplyGuidStorageConvention(
        this ModelConfigurationBuilder configurationBuilder)
    {
        if (EntityGuidConfiguration.ColumnType is { } columnType)
        {
            // Apply the column type to every Guid property in the entire model.
            // This covers primary keys, foreign keys, owned-type properties,
            // and any other Guid scalar.
            configurationBuilder.Properties<Guid>().HaveColumnType(columnType);
        }

        return configurationBuilder;
    }
}
