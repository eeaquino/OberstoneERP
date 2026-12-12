extern alias erp;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using ErpDbContext = erp::OberstoneERP.OberstoneDbContext;

namespace OberstoneERP.Tests;

/// <summary>Read-only SQL Server table-cascade graph inspection; never opens a connection.</summary>
internal static class CascadeDiagnostics
{
    private sealed record Edge(string Principal, string Dependent, string Description);

    public static int Dump()
    {
        using var db = new ErpDbContext(new DbContextOptionsBuilder<ErpDbContext>()
            .UseSqlServer("Server=localhost;Database=OberstoneCascadeDiagnostics_NotOpened;Integrated Security=true;TrustServerCertificate=true")
            .Options);
        return Dump(db.Model, Console.Out);
    }

    public static int Dump(IModel model, TextWriter output, int maxTraversalsPerRoot = 1_000_000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTraversalsPerRoot);
        // Only Cascade and SetNull become database cascading actions. ClientSetNull,
        // ClientCascade, Restrict and NoAction are not graph edges for this diagnostic.
        var edges = model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys())
            .Where(fk => fk.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.SetNull)
            .Where(fk => fk.DeclaringEntityType.GetTableName() is not null
                && fk.PrincipalEntityType.GetTableName() is not null)
            .Select(fk => new Edge(Table(fk.PrincipalEntityType), Table(fk.DeclaringEntityType),
                $"{fk.GetConstraintName() ?? "<unnamed>"} [{fk.DeleteBehavior}] " +
                $"{fk.DeclaringEntityType.Name}({string.Join(",", fk.Properties.Select(p => p.Name))})"))
            .Distinct().OrderBy(edge => edge.Principal, StringComparer.Ordinal)
            .ThenBy(edge => edge.Dependent, StringComparer.Ordinal)
            .ThenBy(edge => edge.Description, StringComparer.Ordinal).ToArray();
        var outgoing = edges.GroupBy(edge => edge.Principal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var roots = edges.SelectMany(edge => new[] { edge.Principal, edge.Dependent })
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var duplicatePairs = 0;
        var cycles = 0;
        var truncated = false;
        output.WriteLine($"Database cascade graph: {roots.Length} tables, {edges.Length} Cascade/SetNull foreign keys.");

        foreach (var root in roots)
        {
            var firstPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new HashSet<string>(StringComparer.Ordinal);
            var cycleEdges = new HashSet<string>(StringComparer.Ordinal);
            var active = new HashSet<string>(StringComparer.Ordinal) { root };
            var path = new List<Edge>();
            var traversals = 0;
            var rootTruncated = false;
            Visit(root);
            if (rootTruncated)
            {
                truncated = true;
                output.WriteLine($"INCOMPLETE root {root}: traversal limit {maxTraversalsPerRoot} reached; raise limit to finish analysis.");
            }

            void Visit(string current)
            {
                if (rootTruncated || !outgoing.TryGetValue(current, out var next)) return;
                foreach (var edge in next)
                {
                    if (++traversals > maxTraversalsPerRoot) { rootTruncated = true; return; }
                    if (active.Contains(edge.Dependent))
                    {
                        if (cycleEdges.Add(edge.Description))
                        {
                            cycles++;
                            output.WriteLine($"CYCLE root {root}: {Format(path.Append(edge))}");
                        }
                        continue; // Enumerate simple paths; never recurse through a cycle.
                    }
                    path.Add(edge);
                    var formatted = Format(path);
                    if (!firstPaths.TryAdd(edge.Dependent, formatted) && duplicates.Add(edge.Dependent))
                    {
                        duplicatePairs++;
                        output.WriteLine($"MULTIPLE PATHS root {root} -> {edge.Dependent}");
                        output.WriteLine($"  first: {firstPaths[edge.Dependent]}");
                        output.WriteLine($"  second: {formatted}");
                    }
                    active.Add(edge.Dependent);
                    Visit(edge.Dependent);
                    active.Remove(edge.Dependent);
                    path.RemoveAt(path.Count - 1);
                    if (rootTruncated) return;
                }
            }
        }
        output.WriteLine($"Summary: {duplicatePairs} duplicate root/target pairs, {cycles} root/cycle-edge findings, incomplete={truncated}.");
        output.WriteLine("Diagnostic only: review each actual SQL Server constraint with its owner; never blanket-change tenant or parent delete semantics.");
        return truncated ? 2 : duplicatePairs > 0 || cycles > 0 ? 1 : 0;
    }

    private static string Table(IReadOnlyEntityType entity)
        => $"{entity.GetSchema() ?? "dbo"}.{entity.GetTableName()}";

    private static string Format(IEnumerable<Edge> path)
        => string.Join(" -> ", path.Select(edge => $"{edge.Principal} --{edge.Description}--> {edge.Dependent}"));
}
