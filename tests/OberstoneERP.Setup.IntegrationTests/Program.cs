using System.Reflection;
using Xunit;

// The standard test host is usable outside DSH. This in-process runner avoids the Windows
// testhost parent-process inspection that fails in this environment; it executes the SAME Facts/Theories.
if (args.Contains("--diagnose-model")) return OberstoneERP.Tests.ModelDiagnostics.Dump();
if (args.Contains("--diagnose-cascades")) return OberstoneERP.Tests.CascadeDiagnostics.Dump();
var filterIndex = Array.IndexOf(args, "--filter");
var filter = filterIndex >= 0 && args.Length > filterIndex + 1 ? args[filterIndex + 1] : null;
var passed = 0; var failed = 0; var skipped = 0;
foreach (var type in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.FullName))
{
    foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public).OrderBy(m => m.Name))
    {
        var fact = method.GetCustomAttribute<FactAttribute>();
        if (fact is null || (filter is not null && !$"{type.FullName}.{method.Name}".Contains(filter, StringComparison.OrdinalIgnoreCase))) continue;
        if (fact.Skip is not null) { skipped++; Console.WriteLine($"SKIP {type.Name}.{method.Name}: {fact.Skip}"); continue; }
        var rows = method.GetCustomAttributes<Xunit.Sdk.DataAttribute>().SelectMany(a => a.GetData(method)).ToArray();
        if (rows.Length == 0) rows = [[]];
        foreach (var row in rows)
        {
            object? instance = null;
            try
            {
                instance = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Test constructor returned null.");
                if (instance is IAsyncLifetime lifetime) await lifetime.InitializeAsync();
                var result = method.Invoke(instance, row);
                if (result is Task task) await task;
                else if (result is ValueTask valueTask) await valueTask;
                passed++;
                Console.WriteLine($"PASS {type.Name}.{method.Name}({string.Join(',', row.Select(x => x?.ToString()))})");
            }
            catch (Exception exception)
            {
                failed++;
                var cause = exception.GetBaseException();
                Console.WriteLine($"FAIL {type.Name}.{method.Name}({string.Join(',', row.Select(x => x?.ToString()))}): {cause.GetType().Name}: {cause.Message}");
                foreach (var line in (cause.StackTrace ?? "").Split(Environment.NewLine).Where(l => l.Contains("OberstoneERP")).Take(8)) Console.WriteLine(line);
            }
            finally
            {
                if (instance is IAsyncLifetime lifetime) await lifetime.DisposeAsync();
                else if (instance is IAsyncDisposable asyncDisposable) await asyncDisposable.DisposeAsync();
                else if (instance is IDisposable disposable) disposable.Dispose();
            }
        }
    }
}
Console.WriteLine($"Tests: {passed} passed, {failed} failed, {skipped} skipped.");
return failed == 0 && passed > 0 ? 0 : 1;
