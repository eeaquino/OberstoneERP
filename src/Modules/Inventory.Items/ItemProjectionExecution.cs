using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

internal static class ItemProjectionExecution
{
    internal static ProjectionExecutionScope? RequireWritable(IProjectionExecutionContext? execution, Guid tenant, Guid company)
    {
        var scope = execution?.Current;
        if (scope is null) return null; // Legacy/live delivery remains supported without optional infrastructure.
        if (scope.ReadOnly) throw new InvalidOperationException("Inventory.Items projection effects are forbidden in a read-only export scope.");
        if (scope.Owner != "Inventory.Items" || scope.TenantId != tenant || scope.GenerationId == Guid.Empty ||
            (company != Guid.Empty && !scope.AllCompanies && scope.CompanyId != company))
            throw new InvalidOperationException("Inventory.Items projection execution scope does not match the fact.");
        return scope;
    }
}
