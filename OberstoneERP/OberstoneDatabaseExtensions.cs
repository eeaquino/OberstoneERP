using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.ValueGeneration;

namespace OberstoneERP.Data;

/// <summary>
/// Fluent helper methods that configure a database provider together with the
/// correct GUID column storage for UUID v7 primary keys and foreign keys.
///
/// <para>
/// <b>First-class providers (built-in support):</b>
/// </para>
/// <list type="table">
///   <item><term>SQL Server</term>      <description><c>uniqueidentifier</c> (native)</description></item>
///   <item><term>PostgreSQL</term>      <description><c>uuid</c> (native)</description></item>
///   <item><term>MySQL / MariaDB</term> <description><c>char(36)</c></description></item>
/// </list>
///
/// <para>
/// <b>Other databases (SQLite, Oracle, Cosmos DB, etc.):</b><br/>
/// Add the appropriate EF Core NuGet package, call the provider's standard
/// <c>UseXxx</c> method, then chain <see cref="ConfigureGuidStorage"/> with the
/// correct column type (or read it from <c>appsettings.json</c> via
/// <see cref="ConfigureGuidStorageFromConfiguration"/>).
/// </para>
/// </summary>
public static class OberstoneDatabaseExtensions
{
    /// <summary>
    /// Configuration key in <c>appsettings.json</c> that specifies the GUID column type
    /// for databases without native UUID support.
    /// </summary>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// {
    ///   "Database": {
    ///     "GuidColumnType": "TEXT"    // for SQLite
    ///   }
    /// }
    /// </code>
    /// </example>
    public const string GuidColumnTypeConfigKey = "Database:GuidColumnType";

    // ────────────────────────────────────────────────────────────────
    //  SQL Server
    // ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the context to use SQL Server with native <c>uniqueidentifier</c> GUID storage.
    /// </summary>
    /// <param name="connectionString">
    /// A standard SQL Server connection string, e.g.
    /// <c>"Server=.;Database=OberstoneERP;Trusted_Connection=True;TrustServerCertificate=True"</c>
    /// </param>
    public static DbContextOptionsBuilder UseOberstoneSqlServer(
        this DbContextOptionsBuilder options,
        string connectionString)
    {
        EntityGuidConfiguration.ColumnType = null; // native uniqueidentifier
        return options.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.MigrationsAssembly(typeof(OberstoneDatabaseExtensions).Assembly.FullName);
        });
    }

    // ────────────────────────────────────────────────────────────────
    //  PostgreSQL
    // ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the context to use PostgreSQL with native <c>uuid</c> GUID storage.
    /// </summary>
    /// <param name="connectionString">
    /// A standard Npgsql connection string, e.g.
    /// <c>"Host=localhost;Database=OberstoneERP;Username=postgres;Password=..."</c>
    /// </param>
    public static DbContextOptionsBuilder UseOberstonePostgreSql(
        this DbContextOptionsBuilder options,
        string connectionString)
    {
        EntityGuidConfiguration.ColumnType = null; // native uuid
        return options.UseNpgsql(connectionString, npgsqlOptions =>
        {
            npgsqlOptions.MigrationsAssembly(typeof(OberstoneDatabaseExtensions).Assembly.FullName);
        });
    }

    // ────────────────────────────────────────────────────────────────
    //  MySQL / MariaDB
    // ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the context to use MySQL or MariaDB.
    /// GUIDs are stored as <c>char(36)</c> because neither MySQL nor MariaDB
    /// has a native UUID column type.
    /// </summary>
    /// <param name="connectionString">
    /// A MySQL connection string, e.g.
    /// <c>"Server=localhost;Database=OberstoneERP;User=root;Password=..."</c>
    /// </param>
    /// <param name="serverVersion">
    /// The detected server version.  Use <c>ServerVersion.AutoDetect(connectionString)</c>
    /// or specify explicitly, e.g. <c>new MySqlServerVersion(new Version(8, 0, 36))</c>.
    /// </param>
    public static DbContextOptionsBuilder UseOberstoneMySql(
        this DbContextOptionsBuilder options,
        string connectionString,
        ServerVersion serverVersion)
    {
        EntityGuidConfiguration.ColumnType = "char(36)";
        return options.UseMySql(connectionString, serverVersion, mySqlOptions =>
        {
            mySqlOptions.MigrationsAssembly(typeof(OberstoneDatabaseExtensions).Assembly.FullName);
        });
    }

    /// <summary>
    /// Configures the context to use MySQL or MariaDB with automatic server version detection.
    /// GUIDs are stored as <c>char(36)</c>.
    /// </summary>
    public static DbContextOptionsBuilder UseOberstoneMySql(
        this DbContextOptionsBuilder options,
        string connectionString)
    {
        return options.UseOberstoneMySql(connectionString, ServerVersion.AutoDetect(connectionString));
    }

    // ────────────────────────────────────────────────────────────────
    //  Custom / other databases (SQLite, Oracle, Cosmos DB, etc.)
    // ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Sets the GUID column type explicitly for databases that do not have a native
    /// UUID type.
    /// </summary>
    /// <param name="columnType">
    /// The column type string.
    /// <list type="bullet">
    ///   <item><c>null</c> — native UUID type (SQL Server, PostgreSQL)</item>
    ///   <item><c>"char(36)"</c> — MySQL / MariaDB</item>
    ///   <item><c>"TEXT"</c> — SQLite</item>
    ///   <item><c>"RAW(16)"</c> — Oracle</item>
    /// </list>
    /// </param>
    /// <example>
    /// <code>
    /// // SQLite example
    /// options.UseSqlite(connectionString).ConfigureGuidStorage("TEXT");
    ///
    /// // Oracle example
    /// options.UseOracle(connectionString).ConfigureGuidStorage("RAW(16)");
    /// </code>
    /// </example>
    public static DbContextOptionsBuilder ConfigureGuidStorage(
        this DbContextOptionsBuilder options,
        string? columnType)
    {
        EntityGuidConfiguration.ColumnType = columnType;
        return options;
    }

    /// <summary>
    /// Reads the GUID column type from <c>IConfiguration</c> (key <c>"Database:GuidColumnType"</c>).
    ///
    /// <para>
    /// This is the recommended way for users to configure a custom database provider
    /// without modifying code.  Add the key to <c>appsettings.json</c>:
    /// </para>
    ///
    /// <code>
    /// {
    ///   "Database": {
    ///     "GuidColumnType": "TEXT"   // or "char(36)", "RAW(16)", null, etc.
    ///   }
    /// }
    /// </code>
    ///
    /// <para>
    /// Then in Program.cs, after adding the custom provider:
    /// </para>
    ///
    /// <code>
    /// options.UseSqlite(connectionString)
    ///        .ConfigureGuidStorageFromConfiguration(builder.Configuration);
    /// </code>
    /// </example>
    public static DbContextOptionsBuilder ConfigureGuidStorageFromConfiguration(
        this DbContextOptionsBuilder options,
        IConfiguration configuration)
    {
        var columnType = configuration[GuidColumnTypeConfigKey];
        // Empty string in config = treat as null (native)
        EntityGuidConfiguration.ColumnType = string.IsNullOrEmpty(columnType) ? null : columnType;
        return options;
    }
}
