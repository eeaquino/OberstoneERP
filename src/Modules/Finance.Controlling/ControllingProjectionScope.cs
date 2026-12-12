using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;

internal static class ControllingProjectionScope
{
    // No execution scope: defer reads to the infrastructure's published-generation query mask.
    public static Guid? ReadGeneration(IProjectionExecutionContext? context, Guid tenant, Guid company) =>
        context?.Current is null ? null : Generation(context, tenant, company);

    public static Guid Generation(IProjectionExecutionContext? context, Guid tenant, Guid company, bool writing = false)
    {
        var scope = context?.Current;
        if (scope is null) return ProjectionGenerations.Legacy;
        if (scope.Owner != "Finance.Controlling" || scope.TenantId != tenant ||
            (company != Guid.Empty && !scope.AllCompanies && scope.CompanyId != company) || scope.GenerationId == Guid.Empty)
            throw new InvalidOperationException("Untrusted or mismatched controlling projection scope.");
        if (writing && scope.ReadOnly) throw new InvalidOperationException("Frozen source scope is read-only.");
        return scope.GenerationId;
    }
}
