extern alias erp;

using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Xunit;
using Policy = erp::OberstoneERP.Infrastructure.Setup.SqlServerCascadeCompatibility;
using ErpDbContext = erp::OberstoneERP.OberstoneDbContext;

namespace OberstoneERP.Tests;

public sealed class SqlServerCascadeCompatibilityTests
{
    [Fact]
    public void Integrated_sql_model_has_exact_actions_and_no_database_cascade_conflicts()
    {
        using var sql = SqlContext();
        Policy.AssertNoDatabaseCascadeConflicts(sql.Model);
        Assert.Equal(121, Policy.Entries.Count);
        var all = sql.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        foreach (var entry in Policy.Entries)
            Assert.Equal(entry.Replacement, Assert.Single(all, fk => Policy.Matches(fk, entry)).DeleteBehavior);
        Assert.Equal(Policy.Entries.Count, Policy.Entries.Select(e => (e.DependentClrType, e.PrincipalClrType, e.PropertyName)).Distinct().Count());
    }

    [Fact]
    public void PostgreSql_keeps_every_original_policy_action_and_matching_fk_shapes()
    {
        using var pg = PgContext();
        using var sql = SqlContext();
        var original = pg.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        foreach (var entry in Policy.Entries)
            Assert.Equal(entry.ExpectedOriginal, Assert.Single(original, fk => Policy.Matches(fk, entry)).DeleteBehavior);
        Assert.Equal(Shape(pg.Model), Shape(sql.Model));
        Assert.Throws<InvalidOperationException>(() => Policy.AssertNoDatabaseCascadeConflicts(pg.Model));
    }

    [Fact]
    public void MySql_keeps_every_original_policy_action_without_a_connection()
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>();
        erp::OberstoneERP.Data.OberstoneDatabaseExtensions.UseOberstoneMySql(options,
            "Server=localhost;Database=CascadePolicy_NotOpened;User=unused;Password=unused",
            new MySqlServerVersion(new Version(8, 0, 36)));
        using var mysql = new ErpDbContext(options.Options);
        var all = mysql.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        foreach (var entry in Policy.Entries)
            Assert.Equal(entry.ExpectedOriginal, Assert.Single(all, fk => Policy.Matches(fk, entry)).DeleteBehavior);
    }

    [Fact]
    public void Policy_only_changes_manifest_delete_actions_without_mutating_model_shapes()
    {
        var builder = UnadaptedBuilder();
        var before = Shape(builder.Model);
        var all = builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        var prior = all.ToDictionary(fk => Key(fk), fk => fk.DeleteBehavior);
        Policy.ApplySqlServerCascadeCompatibility(builder);
        Assert.Equal(before, Shape(builder.Model));
        foreach (var fk in all)
        {
            var entry = Policy.Entries.SingleOrDefault(e => Policy.Matches(fk, e));
            Assert.Equal(entry?.Replacement ?? prior[Key(fk)], fk.DeleteBehavior);
        }
        Policy.AssertNoDatabaseCascadeConflicts(builder.Model);
    }

    [Fact]
    public void Every_fixed_override_is_necessary_for_this_reviewed_graph()
    {
        var builder = UnadaptedBuilder();
        Policy.ApplySqlServerCascadeCompatibility(builder);
        foreach (var entry in Policy.Entries)
        {
            var fk = Assert.Single(builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()), fk => Policy.Matches(fk, entry));
            fk.DeleteBehavior = entry.ExpectedOriginal;
            Assert.Throws<InvalidOperationException>(() => Policy.AssertNoDatabaseCascadeConflicts(builder.Model));
            fk.DeleteBehavior = entry.Replacement;
        }
        Policy.AssertNoDatabaseCascadeConflicts(builder.Model);
    }

    [Fact]
    public void Missing_or_changed_manifest_fk_fails_preflight_without_partial_changes()
    {
        Assert.Throws<InvalidOperationException>(() => Policy.ApplySqlServerCascadeCompatibility(new ModelBuilder()));
        var builder = UnadaptedBuilder();
        var all = builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToArray();
        var last = Policy.Entries[^1];
        Assert.Single(all, fk => Policy.Matches(fk, last)).DeleteBehavior = DeleteBehavior.NoAction;
        var prior = all.ToDictionary(fk => Key(fk), fk => fk.DeleteBehavior);
        Assert.Throws<InvalidOperationException>(() => Policy.ApplySqlServerCascadeCompatibility(builder));
        foreach (var fk in all) Assert.Equal(prior[Key(fk)], fk.DeleteBehavior);
    }

    [Fact]
    public void New_unlisted_database_cycle_is_rejected_not_auto_adapted()
    {
        var builder = UnadaptedBuilder();
        builder.Entity<FutureNode>().HasKey(n => n.Id);
        builder.Entity<FutureNode>().ToTable("FutureUnreviewedCascadeNode");
        builder.Entity<FutureNode>().HasOne<FutureNode>().WithMany().HasForeignKey(n => n.ParentId).OnDelete(DeleteBehavior.Cascade);
        Assert.Throws<InvalidOperationException>(() => Policy.ApplySqlServerCascadeCompatibility(builder));
        Assert.Equal(DeleteBehavior.Cascade, Assert.Single(builder.Model.FindEntityType(typeof(FutureNode))!.GetForeignKeys()).DeleteBehavior);
    }

    [Fact]
    public void Loaded_dependents_keep_client_delete_and_nullable_reference_semantics()
    {
        using var tracked = new ClientSemanticsContext(new DbContextOptionsBuilder<ClientSemanticsContext>()
            .UseSqlServer("Server=localhost;Database=ClientSemantics_NotOpened;Integrated Security=true").Options);
        var parent = new ClientParent { Id = 1 };
        var owned = new ClientOwned { Id = 2, ParentId = 1, Parent = parent };
        var retained = new ClientRetained { Id = 3, ParentId = 1, Parent = parent };
        tracked.Attach(parent);
        tracked.Attach(owned);
        tracked.Attach(retained);
        tracked.Remove(parent);
        tracked.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Deleted, tracked.Entry(owned).State);
        Assert.Null(retained.ParentId);
        Assert.Null(retained.Parent);
        Assert.Equal(EntityState.Modified, tracked.Entry(retained).State);
        // No SaveChanges/EnsureCreated: this verifies tracking without a connection.
    }

    // PostgreSQL baseline intentionally bypasses the host's SQL-only policy. Its
    // convention graph has the same legacy relationships. No connection opens.
    private static ModelBuilder UnadaptedBuilder()
    {
        using var db = PgContext();
        var builder = new ModelBuilder(ConventionSet.CreateConventionSet(db));
        typeof(ErpDbContext).GetMethod("OnModelCreating", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(db, [builder]);
        return builder;
    }

    private static ErpDbContext SqlContext() => new(new DbContextOptionsBuilder<ErpDbContext>()
        .UseSqlServer("Server=localhost;Database=CascadePolicy_NotOpened;Integrated Security=true;TrustServerCertificate=true").Options);
    private static ErpDbContext PgContext() => new(new DbContextOptionsBuilder<ErpDbContext>()
        .UseNpgsql("Host=localhost;Database=CascadePolicy_NotOpened;Username=unused;Password=unused").Options);
    private static string Key(IReadOnlyForeignKey fk) => $"{fk.DeclaringEntityType.Name}|{fk.PrincipalEntityType.Name}|{string.Join(",", fk.Properties.Select(p => p.Name))}";
    private static string[] Shape(IReadOnlyModel model) => model.GetEntityTypes().SelectMany(entity =>
        new[] { $"TABLE|{entity.Name}|{entity.GetTableName()}" }
            .Concat(entity.GetProperties().Select(p => $"PROPERTY|{entity.Name}|{p.Name}|{p.ClrType.FullName}|{p.IsNullable}"))
            .Concat(entity.GetIndexes().Select(i => $"INDEX|{entity.Name}|{string.Join(",", i.Properties.Select(p => p.Name))}|{i.IsUnique}"))
            .Concat(entity.GetForeignKeys().Select(fk => $"FK|{Key(fk)}|{fk.IsRequired}|{string.Join(",", fk.PrincipalKey.Properties.Select(p => p.Name))}")))
        .Order(StringComparer.Ordinal).ToArray();

    private sealed class ClientSemanticsContext(DbContextOptions<ClientSemanticsContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<ClientParent>().HasKey(p => p.Id);
            builder.Entity<ClientOwned>().HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.ClientCascade);
            builder.Entity<ClientRetained>().HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.ClientSetNull);
        }
    }
    private sealed class ClientParent { public int Id { get; set; } }
    private sealed class ClientOwned
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public ClientParent Parent { get; set; } = null!;
    }
    private sealed class ClientRetained
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public ClientParent? Parent { get; set; }
    }

    private sealed class FutureNode
    {
        public Guid Id { get; set; }
        public Guid ParentId { get; set; }
    }
}
