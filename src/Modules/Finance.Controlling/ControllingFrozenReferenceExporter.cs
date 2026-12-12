using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.Controlling;

/// <summary>
/// Authoritative source reads only. The coordinator owns the trusted tenant-wide read scope,
/// serializable snapshot, durable source gate and deterministic exported event identities.
/// V1 has no site, currency, order-status or actor-audit fields: none are invented here.
/// Definition activity is IsActive/AllowPosting/nondeleted only, not complete upstream readiness.
/// Before epoch cutover, derived pure eligibility reconciliation must use rebuilt Company/Site/Currency
/// evidence in the new epoch; neither this exporter nor V1 alone proves that reconciliation.
/// Upstream catalog eligibility must be verified by its owner, not inferred from consumer projections.
/// </summary>
public sealed class ControllingFrozenReferenceExporter(IModuleStore<FinanceControllingModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Finance.Controlling";
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(DimensionReferenceChangedV1) });

    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(writer);
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty ||
            request.GenerationId == Guid.Empty || request.TenantId == Guid.Empty || request.ClaimNumber <= 0 ||
            request.ChunkSize is < 1 or > 100)
            throw Unknown("A correctly owned frozen identity and chunk size 1..100 are required.");

        await Page(store.Query<CostCenter>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, cancellationToken);
        await Page(store.Query<ProfitCenter>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, cancellationToken);
        await Page(store.Query<InternalOrder>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, cancellationToken);
    }

    private static async Task Page<T>(IQueryable<T> source, FrozenExportRequest request,
        IFrozenReferenceWriter writer, CancellationToken ct) where T : BaseEntity
    {
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = source.AsNoTracking();
            if (after is Guid cursor) query = query.Where(x => x.Id.CompareTo(cursor) > 0);
            var page = await query.OrderBy(x => x.Id).Take(request.ChunkSize).ToArrayAsync(ct);
            foreach (var row in page)
            {
                ct.ThrowIfCancellationRequested();
                var fact = Fact(row, request.TenantId);
                await writer.WriteAsync(fact, $"{fact.Kind}/{row.Id:N}", row.Version, ct);
            }
            if (page.Length < request.ChunkSize) return;
            after = page[^1].Id;
        }
    }

    private static DimensionReferenceChangedV1 Fact(BaseEntity row, Guid tenant)
    {
        if (row.TenantId != tenant || row.Id == Guid.Empty || row.Version <= 0)
            throw Unknown("Authoritative dimension identity, tenant or source version is unknown; backfill is required.");
        string kind, code, name; Guid company; bool active; Guid? parent; DateTime? from, to;
        switch (row)
        {
            case CostCenter x:
                kind = "CostCenter"; company = x.CompanyId; code = x.Code; name = x.Name;
                active = x.IsActive && x.AllowPosting; parent = x.ParentCostCenterId; from = x.ValidFrom; to = x.ValidTo; break;
            case ProfitCenter x:
                kind = "ProfitCenter"; company = x.CompanyId; code = x.Code; name = x.Name;
                active = x.IsActive && x.AllowPosting; parent = x.ParentProfitCenterId; from = x.ValidFrom; to = x.ValidTo; break;
            case InternalOrder x:
                if (!Enum.IsDefined(x.Status)) throw Unknown("Authoritative internal-order status is unknown.");
                kind = "InternalOrder"; company = x.CompanyId; code = x.OrderNumber; name = x.Name;
                active = x.IsActive && x.AllowPosting; parent = null; from = x.PlannedStartDate; to = x.PlannedEndDate; break;
            default: throw Unknown("The authoritative master is not in this export contract manifest.");
        }
        var stamp = row.DeletedAt ?? row.ModifiedAt ?? row.CreatedAt;
        if (company == Guid.Empty || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name) ||
            stamp == default || parent == Guid.Empty || (from.HasValue && to.HasValue && to <= from))
            throw Unknown("Authoritative dimension scope, code/name, audit timestamp or applicability is unknown/invalid.");
        var utc = stamp.Kind == DateTimeKind.Local ? stamp.ToUniversalTime() : DateTime.SpecifyKind(stamp, DateTimeKind.Utc);
        return new DimensionReferenceChangedV1
        {
            EventId = Guid.Empty, Timestamp = new DateTimeOffset(utc), TenantId = row.TenantId, CompanyId = company,
            Id = row.Id, Version = row.Version, Kind = kind, Code = code, Name = name,
            IsActive = active && !row.IsDeleted, IsDeleted = row.IsDeleted, ParentId = parent,
            EffectiveFrom = from.HasValue ? DateOnly.FromDateTime(from.Value) : null,
            EffectiveTo = to.HasValue ? DateOnly.FromDateTime(to.Value) : null
        };
    }
    private static InvalidOperationException Unknown(string message) => new("FrozenSourceUnknown: " + message);
}
