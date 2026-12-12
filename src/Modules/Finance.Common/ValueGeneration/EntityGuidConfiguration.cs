namespace OberstoneERP.Modules.Finance.Common.ValueGeneration;

/// <summary>
/// Global configuration for how GUID (UUID v7) primary keys and foreign keys
/// are mapped to the database.
///
/// <para>
/// Different database providers have varying levels of native UUID support.
/// Use the <see cref="OberstoneERP.Data.OberstoneDatabaseExtensions"/> helper
/// methods in Program.cs to set this automatically when choosing a provider,
/// or set <see cref="ColumnType"/> manually before EF Core builds its model.
/// </para>
///
/// <para><b>Provider reference:</b></para>
/// <list type="table">
///   <listheader>
///     <term>Provider</term>
///     <description>ColumnType</description>
///     <description>Notes</description>
///   </listheader>
///   <item>
///     <term>SQL Server</term>
///     <description><c>null</c></description>
///     <description>Native <c>uniqueidentifier</c> type. UUID v7 is stored efficiently and sorted naturally by timestamp thanks to its big-endian layout.</description>
///   </item>
///   <item>
///     <term>PostgreSQL</term>
///     <description><c>null</c></description>
///     <description>Native <c>uuid</c> type. UUID v7 values sort correctly in B-tree indexes.</description>
///   </item>
///   <item>
///     <term>MySQL / MariaDB</term>
///     <description><c>"char(36)"</c></description>
///     <description>No native UUID type. Store as fixed-length CHAR(36) for predictable performance. Collation should be case-insensitive (<c>utf8mb4_general_ci</c>).</description>
///   </item>
///   <item>
///     <term>SQLite</term>
///     <description><c>"TEXT"</c></description>
///     <description>No native UUID type. TEXT stores the standard 36-character GUID string representation, preserving readability and UUID v7 sort order.</description>
///   </item>
///   <item>
///     <term>Oracle</term>
///     <description><c>"RAW(16)"</c></description>
///     <description>No native UUID type. RAW(16) stores the 16 raw bytes in big-endian order, which is the most space-efficient format for Oracle.</description>
///   </item>
/// </list>
/// </summary>
public static class EntityGuidConfiguration
{
    /// <summary>
    /// The database column type used to store all <see cref="Guid"/> values
    /// (primary keys, foreign keys, and any other Guid scalar).
    ///
    /// <para>
    /// Set this <b>before</b> EF Core builds its model (i.e. in Program.cs,
    /// before <c>builder.Build()</c>).  The value is read once during
    /// <c>DbContext.ConfigureConventions</c> and applied to every Guid
    /// property in the model.
    /// </para>
    ///
    /// <para>
    /// <b>null</b> = use the provider's default Guid mapping (correct for
    /// SQL Server and PostgreSQL).
    /// </para>
    /// </summary>
    public static string? ColumnType { get; set; }
}