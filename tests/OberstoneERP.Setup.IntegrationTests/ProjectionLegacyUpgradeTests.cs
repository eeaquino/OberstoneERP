extern alias erp;
using RootDb = erp::OberstoneERP.OberstoneDbContext;
using RootOptions = erp::OberstoneERP.Data.OberstoneDatabaseExtensions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using MySqlConnector;
using Npgsql;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Finance.ItemAccounting;
using OberstoneERP.Modules.Manufacturing.Engineering;
using System.Globalization;
using System.Text;
using System.Reflection;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>
/// TEST-ONLY SYNTHETIC CURRENT-MODEL-MINUS-EPOCH rehearsal, NOT a historical deployed-model snapshot.
/// Old projection keys/indexes are the current keys with GenerationId removed; all other current columns,
/// business FKs (including the 121 reviewed SQL Server action overrides), and business/ACK/history shapes remain.
/// This does NOT certify real deployed Id-only legacy keys, missing canonical source-audit columns, aliases,
/// prior business-version backfills, or production rollback. Generated DDL is applied ONLY to new guarded test DBs.
/// No migration file, application DB operation, or schema modification occurs at application startup.
/// </summary>
public sealed class ProjectionLegacyUpgradeTests
{
    private const string Prefix = "OberstoneSetupTests_";
    private static readonly DateTimeOffset Audit = new(2024, 2, 3, 4, 5, 6, TimeSpan.Zero);
    private static readonly string[] NewEntityBasis =
    [
        "OberstoneERP.Infrastructure.Setup.RootTenantProjectionVisibility",
        "OberstoneERP.Infrastructure.Setup.ProjectionEpochOperation",
        "OberstoneERP.Infrastructure.Setup.ProjectionModuleEpoch",
        "OberstoneERP.Infrastructure.Setup.ProjectionGenerationReceipt",
        "OberstoneERP.Infrastructure.Setup.FrozenExportState",
        "OberstoneERP.Infrastructure.Setup.FrozenExportChunk",
        "OberstoneERP.Infrastructure.Setup.FrozenExportFact",
        "OberstoneERP.Infrastructure.Setup.ProjectionReplayProgress",
        "OberstoneERP.Modules.Manufacturing.Engineering.EngineeringProjectionReceipt"
    ];
    public sealed class DisposableProviderFactAttribute : FactAttribute
    {
        public DisposableProviderFactAttribute(string variable)
        { if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) Skip = "No explicitly supplied disposable provider template: " + variable; }
    }
    [DisposableProviderFact("OBERSTONE_TEST_SQLSERVER")]
    public Task SqlServerSyntheticExistingRowsEpochUpgrade() => Rehearse("SqlServer", "OBERSTONE_TEST_SQLSERVER");
    [DisposableProviderFact("OBERSTONE_TEST_POSTGRESQL")]
    public Task PostgreSqlSyntheticExistingRowsEpochUpgrade() => Rehearse("PostgreSql", "OBERSTONE_TEST_POSTGRESQL");
    [DisposableProviderFact("OBERSTONE_TEST_MYSQL")]
    public Task MySqlSyntheticExistingRowsEpochUpgrade() => Rehearse("MySql", "OBERSTONE_TEST_MYSQL");

    [Fact]
    public void UpgradeGuardRejectsApplicationOrAmbiguousNamesBeforeConnecting()
    {
        foreach (var provider in new[] { "SqlServer", "PostgreSql", "MySql" })
        foreach (var name in new[] { "", "master", "postgres", "mysql", "OberstoneERP", Prefix, Prefix + Guid.Empty.ToString("N"), Prefix + Guid.NewGuid().ToString("N") + "_extra", "oberstonesetuptests_" + Guid.NewGuid().ToString("N"), Prefix + "not-a-guid" })
            Assert.Throws<InvalidOperationException>(() => Guard(provider, TestConnection(provider, name)));
        var id = Guid.NewGuid();
        foreach (var provider in new[] { "SqlServer", "PostgreSql", "MySql" })
        {
            Assert.Equal(Prefix + id.ToString("N"), Guard(provider, TestConnection(provider, Prefix + id.ToString("N"))));
            Assert.Equal(Prefix + id.ToString("D"), Guard(provider, TestConnection(provider, Prefix + id.ToString("D"))));
        }
        Assert.Throws<InvalidOperationException>(() => Guard("SqlServer", TestConnection("SqlServer", Prefix + id.ToString("N")) + ";AttachDbFilename=C:\\app.mdf"));
    }

    [Fact]
    public void ProviderModelDiffIsOnlyDeclaredSyntheticEpochUpgradeNoBusinessDestruction()
    {
        foreach (var provider in new[] { "SqlServer", "PostgreSql", "MySql" })
        {
            var connection = TestConnection(provider, Prefix + Guid.NewGuid().ToString("N"));
            using var current = new RootDb(Options(provider, connection));
            using var legacy = new SyntheticLegacyDb(Options(provider, connection));
            var plan = Plan(legacy, current);
            Assert.True(plan.ProjectionTypes.Length > 20);
            Assert.NotEmpty(GenerateProviderCommands(current, plan.Operations));
            Console.WriteLine($"SYNTHETIC model-only {provider}: {plan.ProjectionTypes.Length} surviving old projection/receipt CLR types, {plan.Operations.Count} epoch DDL operations; no connection opened.");
        }
    }

    private static async Task Rehearse(string provider, string variable)
    {
        var template = Environment.GetEnvironmentVariable(variable) ?? throw new InvalidOperationException("Missing explicitly supplied test provider template.");
        Guard(provider, template); // Even the input template must be a dedicated test name, never application config.
        var connection = CloneFresh(provider, template); var name = Guard(provider, connection);
        var options = Options(provider, connection);
        Console.WriteLine($"SYNTHETIC legacy epoch rehearsal {provider} creates fresh disposable {name}.");
        var created = false;
        try
        {
            await using var legacy = new SyntheticLegacyDb(options);
            await using var current = new RootDb(options);
            var plan = Plan(legacy, current); // Validate declared basis before ANY physical DDL.
            Guard(provider, legacy.Database.GetConnectionString()!);
            Assert.False(await legacy.GetService<IRelationalDatabaseCreator>().ExistsAsync(), "Fresh generated database must not already exist.");
            created = true; // Cleanup our fresh target even if provider schema creation fails partway through.
            Guard(provider, legacy.Database.GetConnectionString()!);
            Assert.True(await legacy.Database.EnsureCreatedAsync(), "Fresh GUID database must not already contain any schema.");
            var seeded = await Seed(legacy, plan.ProjectionTypes);
            var before = await Snapshot(legacy, seeded.Select(s => s.Type).Distinct().ToArray());
            foreach (var type in plan.ProjectionTypes)
                Assert.Null(legacy.Model.FindEntityType(type)!.FindProperty(nameof(ProjectionEntity.GenerationId)));
            Guard(provider, current.Database.GetConnectionString()!);
            var commands = GenerateProviderCommands(current, plan.Operations);
            foreach (var command in commands)
            {
                Guard(provider, current.Database.GetConnectionString()!); // Immediately before each generated test-only alter command.
                await current.Database.ExecuteSqlRawAsync(command.CommandText);
            }
            var after = await Snapshot(current, seeded.Select(s => s.Type).Distinct().ToArray(), legacy.Model);
            Assert.Equal(before, after); // All originally stored columns/payload bytes/clocks are immutable across DDL.
            foreach (var seed in seeded.Where(s => typeof(ProjectionEntity).IsAssignableFrom(s.Type)))
            {
                var entity = current.Model.FindEntityType(seed.Type)!;
                var sql = current.GetService<ISqlGenerationHelper>();
                var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
                var generationColumn = entity.FindProperty(nameof(ProjectionEntity.GenerationId))!.GetColumnName(store)!;
                await using var command = current.Database.GetDbConnection().CreateCommand();
                await current.Database.OpenConnectionAsync();
                command.CommandText = $"SELECT {sql.DelimitIdentifier(generationColumn)} FROM {sql.DelimitIdentifier(store.Name, store.Schema)}";
                var value = await command.ExecuteScalarAsync();
                Assert.Equal(ProjectionGenerations.Legacy, value is Guid g ? g : Guid.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!));
            }
            var next = Guid.NewGuid();
            foreach (var seed in seeded.Where(s => typeof(ProjectionEntity).IsAssignableFrom(s.Type)))
            {
                var clone = Clone(seed.Row, seed.Type, current.Model); ((ProjectionEntity)clone).GenerationId = next;
                current.Add(clone);
            }
            // New infrastructure/Engineering projection receipts had no synthetic old table, unlike the preserved ACK receipt.
            foreach (var type in current.Model.GetEntityTypes().Where(t => typeof(ProjectionReceiptEntity).IsAssignableFrom(t.ClrType) && !plan.ProjectionTypes.Contains(t.ClrType)))
            {
                var row = NewScalar(type, Guid.NewGuid(), Guid.NewGuid()); current.Add(row);
                var clone = Clone(row, type.ClrType, current.Model); ((ProjectionEntity)clone).GenerationId = next; current.Add(clone);
            }
            await current.SaveChangesAsync();
            foreach (var seed in seeded.Where(s => typeof(ProjectionEntity).IsAssignableFrom(s.Type)))
            {
                var entity = current.Model.FindEntityType(seed.Type)!; var sql = current.GetService<ISqlGenerationHelper>();
                await using var command = current.Database.GetDbConnection().CreateCommand();
                command.CommandText = $"SELECT COUNT(*) FROM {sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema())}";
                Assert.Equal(2L, Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture));
            }
            // Verify provider-native uniqueness, including receipt's same event/handler business uniqueness within ONE epoch.
            foreach (var receipt in current.Model.GetEntityTypes().Where(t => typeof(ProjectionReceiptEntity).IsAssignableFrom(t.ClrType)))
            {
                Assert.All(receipt.GetIndexes().Where(i => i.IsUnique), i => Assert.Contains(i.Properties, p => p.Name == nameof(ProjectionEntity.GenerationId)));
                var source = current.ChangeTracker.Entries().First(e => e.Metadata.ClrType == receipt.ClrType).Entity;
                var duplicate = Clone(source, receipt.ClrType, current.Model); ((ProjectionEntity)duplicate).Id = Guid.NewGuid();
                current.Add(duplicate);
                await Assert.ThrowsAsync<DbUpdateException>(() => current.SaveChangesAsync());
                current.Entry(duplicate).State = EntityState.Detached;
            }
            Assert.Equal(before, await Snapshot(current, seeded.Select(s => s.Type).Where(t => !typeof(ProjectionEntity).IsAssignableFrom(t)).Distinct().ToArray(), legacy.Model,
                seeded.Select(s => s.Type).Where(t => !typeof(ProjectionEntity).IsAssignableFrom(t)).ToHashSet(), before));
            Console.WriteLine($"PASS SYNTHETIC {provider} {name}: old rows in {plan.ProjectionTypes.Length} real projection/receipt tables preserved at fixed Legacy, same IDs coexist in standby; {seeded.Count(s => !typeof(ProjectionEntity).IsAssignableFrom(s.Type))} seeded business/ACK/history/messaging types preserved. NOT a production historical-schema certification.");
        }
        finally
        {
            if (created)
            {
                Guard(provider, connection); await using var cleanup = new RootDb(options);
                Guard(provider, cleanup.Database.GetConnectionString()!); await cleanup.Database.EnsureDeletedAsync();
                Console.WriteLine($"Disposed guarded test database {name}.");
            }
        }
    }

    // Test-only equivalent of the actual provider migrator's GenerateUpSql wrapping. MySQL's generator
    // emits helper procedure CALLs; its actual migrator owns the exact corresponding prologue/epilogue.
    // Never invent a replacement SQL helper, skip a command, or invoke Database.Migrate on an application DB.
    private static IReadOnlyList<MigrationCommand> GenerateProviderCommands(RootDb current, IReadOnlyList<MigrationOperation> operations)
    {
        var commands = current.GetService<IMigrationsSqlGenerator>().Generate(operations, current.GetService<IDesignTimeModel>().Model);
        if (!current.Database.IsMySql()) return commands;
        var migrator = current.GetService<IMigrator>();
        if (migrator.GetType().FullName != "Microting.EntityFrameworkCore.MySql.Migrations.Internal.MySqlMigrator")
            throw new InvalidOperationException("Unexpected provider migration helper implementation; rehearsal must be reviewed.");
        var wrap = migrator.GetType().GetMethod("WrapWithCustomCommands", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Actual MySQL provider migration prologue is unavailable; fail closed.");
        return (IReadOnlyList<MigrationCommand>)wrap.Invoke(migrator, [operations, commands, MigrationsSqlGenerationOptions.Default])!;
    }

    private sealed record UpgradePlan(Type[] ProjectionTypes, IReadOnlyList<MigrationOperation> Operations);
    private static UpgradePlan Plan(SyntheticLegacyDb legacy, RootDb current)
    {
        var oldModel = legacy.GetService<IDesignTimeModel>().Model; var model = current.GetService<IDesignTimeModel>().Model;
        var types = oldModel.GetEntityTypes().Where(t => typeof(ProjectionEntity).IsAssignableFrom(t.ClrType)).Select(t => t.ClrType).ToArray();
        var projectionTables = types.Select(t => model.FindEntityType(t)!.GetTableName()).ToHashSet();
        foreach (var old in oldModel.GetEntityTypes().Where(t => !typeof(ProjectionEntity).IsAssignableFrom(t.ClrType)))
        {
            var next = model.FindEntityType(old.ClrType)!;
            Assert.Equal(old.FindPrimaryKey()!.Properties.Select(p => p.Name), next.FindPrimaryKey()!.Properties.Select(p => p.Name));
            Assert.Equal(old.GetForeignKeys().Select(Fk).OrderBy(x => x), next.GetForeignKeys().Select(Fk).OrderBy(x => x));
            Assert.Equal(old.GetIndexes().Select(Index).OrderBy(x => x), next.GetIndexes().Select(Index).OrderBy(x => x));
        }
        foreach (var type in types)
        {
            var next = model.FindEntityType(type)!;
            Assert.Equal(new[] { "TenantId", "CompanyId", "GenerationId", "Id" }, next.FindPrimaryKey()!.Properties.Select(p => p.Name));
            Assert.Equal(ProjectionGenerations.Legacy, next.FindProperty("GenerationId")!.GetDefaultValue());
            Assert.All(next.GetIndexes().Where(i => i.IsUnique), i => Assert.Contains(i.Properties, p => p.Name == "GenerationId"));
        }
        var operations = current.GetService<IMigrationsModelDiffer>().GetDifferences(oldModel.GetRelationalModel(), model.GetRelationalModel());
        Assert.DoesNotContain(operations, o => o is DropTableOperation or DropColumnOperation);
        Assert.DoesNotContain(operations, o => o is DropForeignKeyOperation or AddForeignKeyOperation or AlterColumnOperation);
        Assert.All(operations.OfType<AddColumnOperation>(), c => { Assert.Equal("GenerationId", c.Name); Assert.Contains(c.Table, projectionTables); Assert.Equal(ProjectionGenerations.Legacy, c.DefaultValue); });
        Assert.Equal(types.Length, operations.OfType<AddColumnOperation>().Count());
        Assert.All(operations.OfType<DropPrimaryKeyOperation>(), p => Assert.Contains(p.Table, projectionTables));
        Assert.All(operations.OfType<DropIndexOperation>(), p => Assert.Contains(p.Table, projectionTables));
        return new(types, operations);
        static string Fk(IForeignKey fk) => fk.PrincipalEntityType.ClrType.FullName + "/" + string.Join(',', fk.Properties.Select(p => p.Name)) + "/" + fk.DeleteBehavior;
        static string Index(IIndex index) => string.Join(',', index.Properties.Select(p => p.Name)) + "/" + index.IsUnique;
    }

    private sealed class SyntheticLegacyDb(DbContextOptions<RootDb> options) : RootDb(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model); // Includes full business FK model and the reviewed provider-specific cascade policy.
            foreach (var entity in model.Model.GetEntityTypes().Where(t => NewEntityBasis.Contains(t.ClrType.FullName)).ToArray()) model.Ignore(entity.ClrType);
            foreach (var entity in model.Model.GetEntityTypes().Where(t => typeof(ProjectionEntity).IsAssignableFrom(t.ClrType)).ToArray())
            {
                if (entity.GetForeignKeys().Any() || entity.GetReferencingForeignKeys().Any()) throw new InvalidOperationException("Synthetic epoch basis cannot guess projection FK remapping.");
                var builder = model.Entity(entity.ClrType);
                builder.HasKey(entity.FindPrimaryKey()!.Properties.Where(p => p.Name != "GenerationId").Select(p => p.Name).ToArray());
                foreach (var index in entity.GetIndexes().Where(i => i.Properties.Any(p => p.Name == "GenerationId")).ToArray())
                {
                    var fields = index.Properties.Where(p => p.Name != "GenerationId").Select(p => p.Name).ToArray(); var unique = index.IsUnique;
                    entity.RemoveIndex(index);
                    if (fields.Length > 0 && !entity.GetIndexes().Any(i => i.Properties.Select(p => p.Name).SequenceEqual(fields))) builder.HasIndex(fields).IsUnique(unique);
                }
                builder.Ignore("GenerationId");
            }
        }
    }

    private sealed record Seeded(Type Type, object Row);
    private static async Task<List<Seeded>> Seed(SyntheticLegacyDb db, Type[] projections)
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var currency = Guid.NewGuid(); var rows = new List<Seeded>();
        var t = new Tenant { Id = tenant, Code = "LEGACY", Name = "Legacy", CreatedAt = Audit.UtcDateTime, Version = 17 };
        var c = new Currency { Id = currency, TenantId = tenant, Code = "USD", Name = "Dollar", Symbol = "$", CreatedAt = Audit.UtcDateTime, Version = 19 };
        db.AddRange(t, c); rows.Add(new(typeof(Tenant), t)); rows.Add(new(typeof(Currency), c)); await db.SaveChangesAsync();
        var co = new Company { Id = company, TenantId = tenant, Code = "LEGACY", Name = "Legacy company", DefaultCurrencyId = currency, CreatedAt = Audit.UtcDateTime, Version = 23 };
        db.Add(co); rows.Add(new(typeof(Company), co)); await db.SaveChangesAsync();
        var uom = new UnitOfMeasure { Id = Guid.NewGuid(), TenantId = tenant, Code = "EA", Name = "Each", CreatedAt = Audit.UtcDateTime, Version = 29 };
        var group = new ItemGroup { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "GROUP", Name = "Group", CreatedAt = Audit.UtcDateTime, Version = 31 };
        db.AddRange(uom, group); rows.Add(new(typeof(UnitOfMeasure), uom)); rows.Add(new(typeof(ItemGroup), group)); await db.SaveChangesAsync();
        var part = new Item { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, ItemGroupId = group.Id, BaseUomId = uom.Id, ItemNumber = "PART", Name = "Immutable part", CreatedAt = Audit.UtcDateTime, Version = 37, UnitCost = 12.34m };
        var history = new ResolutionSnapshot { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, PartId = part.Id, Version = 41, PartSourceVersion = 37, EffectiveDate = DateOnly.FromDateTime(Audit.UtcDateTime), ResultJson = "{\"immutableHistory\":true,\"sourceVersion\":37}", ModifiedAt = Audit };
        var profile = new PostingProfile { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Code = "RELEASED", Name = "Released economics", FamilyId = Guid.NewGuid(), IsReleased = true, Version = 43, MappingsJson = "[{\"Role\":0,\"Mode\":2}]", ModifiedAt = Audit };
        var ack = new EngineeringReceipt { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, EventId = Guid.NewGuid(), Handler = "legacy-ack", Version = 47, ModifiedAt = Audit };
        var audit = new AuditLog { Id = Guid.NewGuid(), TenantId = tenant, CompanyId = company, EntityType = "Item", EntityId = part.Id, FieldName = "UnitCost", OldValue = "10.00", NewValue = "12.34", ChangedAt = Audit.UtcDateTime, CreatedAt = Audit.UtcDateTime, Version = 53 };
        foreach (var row in new object[] { part, history, profile, ack, audit }) { db.Add(row); rows.Add(new(row.GetType(), row)); }
        foreach (var type in projections) { var row = NewScalar(db.Model.FindEntityType(type)!, tenant, company); db.Add(row); rows.Add(new(type, row)); }
        foreach (var type in db.Model.GetEntityTypes().Where(t => t.ClrType.FullName == "OberstoneERP.Infrastructure.Setup.SetupEventReceipt" ||
            (t.ClrType.Namespace?.StartsWith("Anoi.ModuleMessenger", StringComparison.Ordinal) == true && (t.ClrType.Name == "ConsumerOffset" || t.ClrType.Name == "EventLog"))))
        { var row = NewScalar(type, tenant, company); db.Add(row); rows.Add(new(type.ClrType, row)); }
        await db.SaveChangesAsync(); return rows;
    }

    private static object NewScalar(IEntityType type, Guid tenant, Guid company)
    {
        var row = Activator.CreateInstance(type.ClrType)!;
        foreach (var property in type.GetProperties())
        {
            if (property.PropertyInfo?.CanWrite != true || property.ValueGenerated != ValueGenerated.Never) continue;
            var clr = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType; object? value = null;
            if (clr == typeof(Guid)) value = property.Name == "TenantId" ? tenant : property.Name == "CompanyId" ? company : property.Name == "GenerationId" ? ProjectionGenerations.Legacy : Guid.NewGuid();
            else if (clr == typeof(string))
            { var text = property.Name.EndsWith("Json", StringComparison.Ordinal) ? "{\"rehearsal\":\"immutable\",\"sourceVersion\":5}" : property.Name.Contains("Hash") || property.Name.Contains("Digest") ? new string('A', 64) : "legacy-" + property.Name; value = text[..Math.Min(text.Length, property.GetMaxLength() ?? text.Length)]; }
            else if (clr == typeof(long)) value = 5L;
            else if (clr == typeof(int)) value = 5;
            else if (clr == typeof(bool)) value = true;
            else if (clr == typeof(decimal)) value = 12.34m;
            else if (clr == typeof(DateTimeOffset)) value = Audit;
            else if (clr == typeof(DateTime)) value = Audit.UtcDateTime;
            else if (clr == typeof(DateOnly)) value = DateOnly.FromDateTime(Audit.UtcDateTime);
            else if (clr == typeof(byte[])) value = Encoding.UTF8.GetBytes("immutable historical payload");
            else if (clr.IsEnum) value = Enum.GetValues(clr).GetValue(0);
            if (value is not null) property.PropertyInfo.SetValue(row, value);
        }
        return row;
    }
    private static object Clone(object row, Type type, IModel model)
    {
        var clone = Activator.CreateInstance(type)!;
        foreach (var property in model.FindEntityType(type)!.GetProperties())
            if (property.PropertyInfo?.CanWrite == true && property.ValueGenerated == ValueGenerated.Never) property.PropertyInfo.SetValue(clone, property.PropertyInfo.GetValue(row));
        return clone;
    }

    private static async Task<string> Snapshot(DbContext db, Type[] types, IModel? original = null,
        HashSet<Type>? replaceOnly = null, string? earlier = null)
    {
        var sql = db.GetService<ISqlGenerationHelper>(); var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // When comparing only preserved business types after standby insertion, retain old projection snapshots verbatim.
        if (replaceOnly is not null && earlier is not null)
            foreach (var line in earlier.Split('\n', StringSplitOptions.RemoveEmptyEntries)) { var tab = line.IndexOf('\t'); result[line[..tab]] = line[(tab + 1)..]; }
        await db.Database.OpenConnectionAsync();
        foreach (var type in types)
        {
            var entity = (original ?? db.Model).FindEntityType(type)!; var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
            var columns = entity.GetProperties().Select(p => p.GetColumnName(table)!).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT {string.Join(',', columns.Select(sql.DelimitIdentifier))} FROM {sql.DelimitIdentifier(table.Name, table.Schema)}";
            var rows = new List<string>(); await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) rows.Add(string.Join('|', Enumerable.Range(0, columns.Length).Select(i => reader.IsDBNull(i) ? "<NULL>" : reader.GetValue(i) is byte[] bytes ? Convert.ToHexString(bytes) : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture))));
            result[type.FullName!] = string.Join(';', rows.OrderBy(x => x, StringComparer.Ordinal));
        }
        return string.Join('\n', result.Select(x => x.Key + "\t" + x.Value));
    }

    private static DbContextOptions<RootDb> Options(string provider, string connection)
    {
        Guard(provider, connection); var b = new DbContextOptionsBuilder<RootDb>();
        switch (provider)
        {
            case "SqlServer": RootOptions.UseOberstoneSqlServer(b, connection); break;
            case "PostgreSql": RootOptions.UseOberstonePostgreSql(b, connection); break;
            case "MySql": RootOptions.UseOberstoneMySql(b, connection, new MySqlServerVersion(new Version(8, 0, 36))); break;
            default: throw new InvalidOperationException("Unknown guarded provider.");
        }
        return b.Options;
    }
    private static string CloneFresh(string provider, string connection)
    {
        var name = Prefix + Guid.NewGuid().ToString("N");
        return provider switch
        {
            "SqlServer" => new SqlConnectionStringBuilder(connection) { InitialCatalog = name }.ConnectionString,
            "PostgreSql" => new NpgsqlConnectionStringBuilder(connection) { Database = name }.ConnectionString,
            "MySql" => new MySqlConnectionStringBuilder(connection) { Database = name }.ConnectionString,
            _ => throw new InvalidOperationException("Unknown guarded provider.")
        };
    }
    private static string TestConnection(string provider, string name) => provider switch
    {
        "SqlServer" => new SqlConnectionStringBuilder { DataSource = "unused", InitialCatalog = name }.ConnectionString,
        "PostgreSql" => new NpgsqlConnectionStringBuilder { Host = "unused", Database = name }.ConnectionString,
        "MySql" => new MySqlConnectionStringBuilder { Server = "unused", Database = name }.ConnectionString,
        _ => throw new InvalidOperationException("Unknown guarded provider.")
    };
    private static string Guard(string provider, string connection)
    {
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Explicit guarded disposable test connection required.");
        string name;
        switch (provider)
        {
            case "SqlServer": var sql = new SqlConnectionStringBuilder(connection); if (!string.IsNullOrEmpty(sql.AttachDBFilename)) throw new InvalidOperationException("Attached application files forbidden."); name = sql.InitialCatalog; break;
            case "PostgreSql": name = new NpgsqlConnectionStringBuilder(connection).Database ?? ""; break;
            case "MySql": name = new MySqlConnectionStringBuilder(connection).Database; break;
            default: throw new InvalidOperationException("Unknown guarded provider.");
        }
        var suffix = name.StartsWith(Prefix, StringComparison.Ordinal) ? name[Prefix.Length..] : "";
        if (!(Guid.TryParseExact(suffix, "N", out var id) || Guid.TryParseExact(suffix, "D", out id)) || id == Guid.Empty)
            throw new InvalidOperationException("Only exactly OberstoneSetupTests_<nonemptyGUID N/D> is allowed.");
        return name;
    }
}
