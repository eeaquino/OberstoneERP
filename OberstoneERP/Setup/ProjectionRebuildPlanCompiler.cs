using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed record ProjectionExportPlan(string Owner, IReadOnlyList<string> Contracts,
    IReadOnlyList<FrozenProjectionReadDependency> ReadDependencies);
public sealed record ProjectionRebuildExecutionPlan(string Digest, IReadOnlyList<ProjectionExportPlan> Authoritative,
    IReadOnlyList<ProjectionExportPlan> Derived, IReadOnlyList<IReadOnlyList<string>> DerivedWaves);

/// <summary>Closed metadata preflight only. This is a dependency plan, never source/progress/cutover evidence.</summary>
public static class ProjectionRebuildPlanCompiler
{
    public static ProjectionRebuildExecutionPlan Compile(IServiceProvider services)
    {
        var authoritative = services.GetServices<IFrozenReferenceExporter>().ToArray();
        var derived = services.GetServices<IFrozenDerivedReferenceExporter>().ToArray();
        var registry = services.GetRequiredService<FrozenContractRegistry>();
        var expected = services.GetServices<IOwnerExpectedProjectionBuilder>().ToArray();
        var actual = services.GetServices<IOwnerActualProjectionReader>().ToArray();
        var owners = SetupComposition.Owners.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!authoritative.Select(x => x.Owner).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(owners) ||
            derived.Length != 5 || derived.Select(x => x.Owner).Distinct(StringComparer.Ordinal).Count() != derived.Length ||
            derived.Any(x => !owners.Contains(x.Owner, StringComparer.Ordinal)))
            throw new InvalidOperationException("RebuildExportCompositionIncomplete");
        var consumerOwners = owners.Where(x => x != "Finance.Common").ToArray();
        if (!expected.Select(x => x.Owner).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(consumerOwners) ||
            !actual.Select(x => x.Owner).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(consumerOwners))
            throw new InvalidOperationException("RebuildIndependentCanonicalCompositionIncomplete");

        ProjectionExportPlan Describe(IFrozenReferenceExporter exporter, IReadOnlyCollection<FrozenProjectionReadDependency> dependencies)
        {
            var contracts = exporter.ContractTypes.Select(type =>
            {
                if (!registry.Contains(type) || type.Assembly.GetName().Name != exporter.Owner + ".Contracts")
                    throw new InvalidOperationException("RebuildPublisherContractOwnershipMismatch");
                return registry.Name(type);
            }).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (contracts.Length == 0 || contracts.Distinct(StringComparer.Ordinal).Count() != contracts.Length)
                throw new InvalidOperationException("RebuildExportContractsInvalid");
            return new(exporter.Owner, Array.AsReadOnly(contracts), Array.AsReadOnly(dependencies
                .OrderBy(x => x.Publisher, StringComparer.Ordinal).ThenBy(x => x.ContractName, StringComparer.Ordinal)
                .ThenBy(x => x.Kind).ToArray()));
        }
        var authPlans = authoritative.Select(x => Describe(x, Array.Empty<FrozenProjectionReadDependency>()))
            .OrderBy(x => x.Owner, StringComparer.Ordinal).ToArray();
        var derivedPlans = derived.Select(x => Describe(x, x.ReadDependencies))
            .OrderBy(x => x.Owner, StringComparer.Ordinal).ToArray();
        foreach (var builder in expected)
        {
            var manifest = builder.SourceContracts;
            if (manifest.Count == 0 || manifest.DistinctBy(x => x.SourceAlias).Count() != manifest.Count ||
                manifest.DistinctBy(x => (x.Publisher, x.ContractName)).Count() != manifest.Count)
                throw new InvalidOperationException("RebuildConsumerSourceManifestInvalid");
            foreach (var source in manifest)
            {
                if (string.IsNullOrWhiteSpace(source.SourceAlias) ||
                    !authPlans.Concat(derivedPlans).Any(x => x.Owner == source.Publisher && x.Contracts.Contains(source.ContractName, StringComparer.Ordinal)))
                    throw new InvalidOperationException("RebuildConsumerSourceUnavailable");
                _ = registry.Resolve(source.ContractName);
            }
        }
        var waves = OrderDerivedWaves(authPlans, derivedPlans);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { Authoritative = authPlans, Derived = derivedPlans, DerivedWaves = waves });
        return new(RebuildProofs.Digest(bytes), Array.AsReadOnly(authPlans), Array.AsReadOnly(derivedPlans), waves);
    }

    public static IReadOnlyList<IReadOnlyList<string>> OrderDerivedWaves(
        IReadOnlyList<ProjectionExportPlan> authoritative, IReadOnlyList<ProjectionExportPlan> derived)
    {
        if (authoritative.Select(x => x.Owner).Distinct(StringComparer.Ordinal).Count() != authoritative.Count ||
            derived.Select(x => x.Owner).Distinct(StringComparer.Ordinal).Count() != derived.Count)
            throw new InvalidOperationException("RebuildDependencyPublisherAmbiguous");
        var dependencies = derived.ToDictionary(x => x.Owner, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var exporter in derived)
        {
            if (exporter.ReadDependencies.Distinct().Count() != exporter.ReadDependencies.Count)
                throw new InvalidOperationException("RebuildDependencyDuplicate");
            foreach (var input in exporter.ReadDependencies)
            {
                if (string.IsNullOrWhiteSpace(input.Publisher) || string.IsNullOrWhiteSpace(input.ContractName))
                    throw new InvalidOperationException("RebuildDependencyInvalid");
                var available = input.Kind switch
                {
                    ProjectionImportKind.AuthoritativeFrozen => authoritative,
                    ProjectionImportKind.DerivedReconciliation => derived,
                    _ => throw new InvalidOperationException("RebuildDependencyPhaseInvalid")
                };
                if (!available.Any(x => x.Owner == input.Publisher && x.Contracts.Contains(input.ContractName, StringComparer.Ordinal)))
                    throw new InvalidOperationException("RebuildDependencyContractUnavailable");
                if (input.Kind == ProjectionImportKind.DerivedReconciliation) dependencies[exporter.Owner].Add(input.Publisher);
            }
        }
        var remaining = dependencies.Keys.ToHashSet(StringComparer.Ordinal);
        var waves = new List<IReadOnlyList<string>>();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(owner => !dependencies[owner].Any(remaining.Contains))
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (ready.Length == 0) throw new InvalidOperationException("RebuildDerivedDependencyCycle");
            waves.Add(Array.AsReadOnly(ready));
            remaining.ExceptWith(ready);
        }
        return waves.AsReadOnly();
    }
}
