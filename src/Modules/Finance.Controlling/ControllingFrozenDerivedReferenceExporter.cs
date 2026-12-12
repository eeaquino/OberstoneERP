using Microsoft.EntityFrameworkCore;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.Controlling;

/// <summary>Pure second wave. Source facts retain their exact authoritative version, audit and
/// applicability; only contract eligibility is reconciled against rebuilt epoch evidence.</summary>
public sealed class ControllingFrozenDerivedReferenceExporter(
    IModuleStore<FinanceControllingModule> store, IProjectionExecutionContext execution) : IFrozenDerivedReferenceExporter
{
    public string Owner => "Finance.Controlling";
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(DimensionReferenceChangedV1) });
    // Readiness queries only Company/Site scope evidence and tenant-global Currency evidence.
    // Own parent masters are source reads, not foreign projection dependencies.
    public IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies { get; } = Array.AsReadOnly(new[] {
        new FrozenProjectionReadDependency("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, ProjectionImportKind.AuthoritativeFrozen),
        new FrozenProjectionReadDependency("Finance.Common", typeof(BootstrapReferenceChangedV1).FullName!, ProjectionImportKind.AuthoritativeFrozen)
    });

    public Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(writer);
        var scope = execution.Current;
        // Validate the genuine infrastructure scope before even constructing a source query.
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty ||
            request.TenantId == Guid.Empty || request.GenerationId == Guid.Empty || request.GenerationId == ProjectionGenerations.Legacy || request.ClaimNumber <= 0 ||
            request.ChunkSize is < 1 or > 100 || scope is null || scope.Owner != Owner ||
            scope.Kind != ProjectionExecutionKind.DerivedExportReconciliation || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.TenantId != request.TenantId ||
            scope.GenerationId != request.GenerationId || scope.OperationId != request.OperationId || scope.ClaimNumber != request.ClaimNumber)
            throw new InvalidOperationException("FrozenSourceUnknown: A matching trusted read-only all-company derived epoch scope is required.");
        cancellationToken.ThrowIfCancellationRequested();
        // Reuse the authoritative bounded master stream rather than duplicating its V1 field/audit rules.
        return new ControllingFrozenReferenceExporter(store).ExportAsync(request,
            new ReconcileWriter(store, request, writer), cancellationToken);
    }

    private static InvalidOperationException Missing() => new("FrozenSourceUnknown: Own source is missing or no longer matches the captured source version.");

    private sealed class ReconcileWriter(IModuleStore<FinanceControllingModule> store, FrozenExportRequest request,
        IFrozenReferenceWriter writer) : IFrozenReferenceWriter
    {
        public async Task WriteAsync(IIntegrationEvent sourceFact, string key, long version, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var fact = (DimensionReferenceChangedV1)sourceFact;
            // Full owner masters supply raw readiness dependencies. No stored consumer DTO is a source.
            DimensionRow row;
            switch (fact.Kind)
            {
                case "CostCenter":
                    var c = await store.Query<CostCenter>().IgnoreQueryFilters().AsNoTracking()
                        .SingleOrDefaultAsync(x => x.TenantId == request.TenantId && x.CompanyId == fact.CompanyId && x.Id == fact.Id, ct);
                    if (c is null || c.Version != version) throw Missing();
                    row = new() { SiteId = c.SiteId, ParentId = c.ParentCostCenterId };
                    break;
                case "ProfitCenter":
                    var p = await store.Query<ProfitCenter>().IgnoreQueryFilters().AsNoTracking()
                        .SingleOrDefaultAsync(x => x.TenantId == request.TenantId && x.CompanyId == fact.CompanyId && x.Id == fact.Id, ct);
                    if (p is null || p.Version != version) throw Missing();
                    row = new() { SiteId = p.SiteId, ParentId = p.ParentProfitCenterId };
                    break;
                case "InternalOrder":
                    var o = await store.Query<InternalOrder>().IgnoreQueryFilters().AsNoTracking()
                        .SingleOrDefaultAsync(x => x.TenantId == request.TenantId && x.CompanyId == fact.CompanyId && x.Id == fact.Id, ct);
                    if (o is null || o.Version != version) throw Missing();
                    row = new() { SiteId = o.SiteId, CurrencyId = o.CurrencyId,
                        ResponsibleCostCenterId = o.ResponsibleCostCenterId, SettlementCostCenterId = o.SettlementCostCenterId };
                    break;
                default: throw new InvalidOperationException("FrozenSourceUnknown: Unregistered owner master kind.");
            }
            var ready = await DimensionPublisher.ReferenceReady(store, request.TenantId, fact.CompanyId,
                fact.Kind, row, ct, request.GenerationId, frozen: true);
            fact = fact with { IsActive = fact.IsActive && ready };
            ct.ThrowIfCancellationRequested();
            await writer.WriteAsync(fact, key, version, ct);
        }
    }
}
