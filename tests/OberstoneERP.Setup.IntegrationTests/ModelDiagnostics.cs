using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using OberstoneERP.Data;

namespace OberstoneERP.Tests;

internal static class ModelDiagnostics
{
    public static int Dump()
    {
        // Construct the convention model before validation; never open a database connection.
        using var db = new OberstoneDbContext(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite("Data Source=:memory:").Options);
        using var empty = new DbContext(new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options);
        var builder = new ModelBuilder(ConventionSet.CreateConventionSet(empty));
        typeof(OberstoneDbContext).GetMethod("OnModelCreating", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(db, [builder]);
        foreach (var group in builder.Model.GetEntityTypes().Where(t => t.GetTableName() is not null)
            .GroupBy(t => (Schema: t.GetSchema(), Table: t.GetTableName())).Where(g => g.Count() > 1))
        {
            Console.WriteLine($"TABLE {group.Key.Schema}.{group.Key.Table}");
            foreach (var entity in group) Console.WriteLine($"  {entity.ClrType.FullName}");
        }
        return 0;
    }
}
