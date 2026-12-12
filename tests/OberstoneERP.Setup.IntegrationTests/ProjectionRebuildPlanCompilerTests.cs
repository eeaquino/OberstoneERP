using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Setup.IntegrationTests;

/// <summary>Dependency-algorithm fixtures are metadata-only, not successful rebuild participants.</summary>
public sealed class ProjectionRebuildPlanCompilerTests
{
    [Fact]
    public void ExplicitDerivedInputsDetermineStableWavesRatherThanFeatureNameGuesses()
    {
        var auth = new[] { Plan("Source", "Catalog") };
        var derived = new[] { Plan("Accounting", "Readiness", Dep("Chart", "Account")),
            Plan("Costing", "Cost", Dep("Source", "Catalog", ProjectionImportKind.AuthoritativeFrozen)),
            Plan("Chart", "Account", Dep("Source", "Catalog", ProjectionImportKind.AuthoritativeFrozen)) };
        var waves = ProjectionRebuildPlanCompiler.OrderDerivedWaves(auth, derived);
        Assert.Equal(new[] { "Chart", "Costing" }, waves[0]);
        Assert.Equal(new[] { "Accounting" }, waves[1]);
        var reordered = ProjectionRebuildPlanCompiler.OrderDerivedWaves(auth, derived.Reverse().ToArray());
        Assert.Equal(waves.Select(x => string.Join(',', x)), reordered.Select(x => string.Join(',', x)));
    }

    [Fact]
    public void CyclesAndSelfDependenciesFailBeforeAnyExport()
    {
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves([], [
            Plan("A", "AEvent", Dep("B", "BEvent")), Plan("B", "BEvent", Dep("A", "AEvent"))]));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves([], [Plan("A", "AEvent", Dep("A", "AEvent"))]));
    }

    [Fact]
    public void MissingContractOrWrongPhaseCannotBorrowSomeOtherPublishersEvidence()
    {
        var auth = new[] { Plan("Source", "Catalog") };
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(auth,
            [Plan("Consumer", "Result", Dep("Source", "Other", ProjectionImportKind.AuthoritativeFrozen))]));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(auth,
            [Plan("Consumer", "Result", Dep("Source", "Catalog"))]));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(auth,
            [Plan("Consumer", "Result", Dep("Other", "Catalog", ProjectionImportKind.AuthoritativeFrozen))]));
    }

    [Fact]
    public void AmbiguousPublishersDuplicateDependenciesAndInvalidPhaseReject()
    {
        var dependency = Dep("Source", "Catalog", ProjectionImportKind.AuthoritativeFrozen);
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(
            [Plan("Source", "Catalog"), Plan("Source", "Other")], []));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(
            [Plan("Source", "Catalog")], [Plan("Consumer", "Result", dependency, dependency)]));
        Assert.Throws<InvalidOperationException>(() => ProjectionRebuildPlanCompiler.OrderDerivedWaves(
            [Plan("Source", "Catalog")], [Plan("Consumer", "Result", dependency with { Kind = (ProjectionImportKind)999 })]));
    }

    [Fact]
    public void ExplicitNoForeignReadExporterAndEmptyDerivedSetAreValidMetadata()
    {
        Assert.Empty(ProjectionRebuildPlanCompiler.OrderDerivedWaves([], []));
        var waves = ProjectionRebuildPlanCompiler.OrderDerivedWaves([], [Plan("OwnMasterOnly", "Result")]);
        Assert.Equal(new[] { "OwnMasterOnly" }, Assert.Single(waves));
    }

    private static ProjectionExportPlan Plan(string owner, string contract, params FrozenProjectionReadDependency[] dependencies) =>
        new(owner, Array.AsReadOnly(new[] { contract }), Array.AsReadOnly(dependencies));
    private static FrozenProjectionReadDependency Dep(string owner, string contract,
        ProjectionImportKind kind = ProjectionImportKind.DerivedReconciliation) => new(owner, contract, kind);
}
