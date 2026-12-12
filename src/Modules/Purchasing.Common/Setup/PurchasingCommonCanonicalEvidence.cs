using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Purchasing.Common.Setup;

/// <summary>Independent reconstruction from closed publisher facts, never from handlers, master tables or existing projections.</summary>
public sealed class PurchasingCommonExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public string Owner => "Purchasing.Common";
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[]
    {
        new ProjectionSourceContract("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, "Scope"),
        new ProjectionSourceContract("Finance.Common", typeof(BootstrapReferenceChangedV1).FullName!, "Currency"),
        new ProjectionSourceContract("Inventory.Common", typeof(InventoryReferenceChangedV1).FullName!, "Uom")
    });
    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default)
    {
        dataset.Validate(); ct.ThrowIfCancellationRequested();
        if (dataset.Binding.ConsumerOwner != Owner || dataset.Sources.Count != Sources.Count ||
            !dataset.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal)))
            throw new InvalidOperationException("Purchasing.Common requires its closed Scope, Currency and Uom publisher manifest.");
        // All three facets share one physical projection table/key: do not invent per-alias identity.
        var rows = new Dictionary<(Guid Company, Guid Id), (CanonicalProjectionRow Row, ProjectionFactOrigin Origin)>();
        await Read<ScopeReferenceChangedV1>("Scope", m =>
        {
            Audit(m.EventId, m.TenantId, m.Id, m.Version, m.Timestamp);
            if (m.Kind != "Company") return null;
            if (m.CompanyId == Guid.Empty || m.Id != m.CompanyId) throw new InvalidOperationException("Invalid company reference identity.");
            return Row(m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp, new { m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted });
        });
        await Read<BootstrapReferenceChangedV1>("Currency", m =>
        {
            Audit(m.EventId, m.TenantId, m.Id, m.Version, m.Timestamp);
            if (m.Kind != "Currency") return null;
            if (m.CompanyId != Guid.Empty) throw new InvalidOperationException("Currency references are tenant-global.");
            return Row(m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp, new { m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted });
        });
        await Read<InventoryReferenceChangedV1>("Uom", m =>
        {
            Audit(m.EventId, m.TenantId, m.Id, m.Version, m.Timestamp);
            if (m.Kind != "Uom") return null;
            if (m.CompanyId != Guid.Empty) throw new InvalidOperationException("Uom references are tenant-global.");
            return Row(m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp, new { m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted });
        });
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding, rows.Values.Select(x => x.Row), ct);

        CanonicalProjectionRow Row<T>(string kind, Guid company, Guid id, long version, DateTimeOffset timestamp, T fields) =>
            new(new(Owner, "Catalog:" + kind, dataset.Binding.TenantId, company, id), version, timestamp, ProjectionCanonicalEvidence.StableJson(fields));
        void Audit(Guid eventId, Guid tenant, Guid id, long version, DateTimeOffset timestamp)
        {
            if (eventId == Guid.Empty || tenant != dataset.Binding.TenantId || id == Guid.Empty || version < 1 || timestamp == default)
                throw new InvalidOperationException("Source identity/version/audit does not bind to the dataset.");
        }
        async Task Read<T>(string alias, Func<T, CanonicalProjectionRow?> map) where T : class, IIntegrationEvent
        {
            var phase = ProjectionFactOrigin.AuthoritativeFrozen; long position = -1;
            await foreach (var entry in facts.ReadAsync<T>(dataset, ct).WithCancellation(ct))
            {
                ct.ThrowIfCancellationRequested();
                if (!Enum.IsDefined(entry.Origin) || entry.Origin < phase || entry.SourceAlias != alias || entry.Position < 0 ||
                    (entry.Origin == phase && entry.Position <= position) ||
                    (entry.Origin == ProjectionFactOrigin.PostFreezeDelta ?
                        entry.SealId != Guid.Empty || entry.Position <= dataset.FrozenHead || entry.Position > dataset.Binding.Head : entry.SealId == Guid.Empty) ||
                    !RebuildProofs.IsDigest(entry.PayloadDigest) || entry.PayloadDigest !=
                        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))
                    throw new InvalidOperationException("Unsealed, conflicting, unordered or unbounded publisher evidence.");
                phase = entry.Origin; position = entry.Position;
                var row = map(entry.Fact); if (row is null) continue;
                var key = (row.Key.CompanyId, row.Key.Id);
                if (rows.TryGetValue(key, out var old))
                {
                    if (old.Row.Key != row.Key) throw new InvalidOperationException("Source identity cannot move between catalog facets.");
                    if (row.SourceVersion < old.Row.SourceVersion) continue;
                    if (row.SourceVersion == old.Row.SourceVersion)
                    {
                        var same = old.Row.SourceTimestamp.ToUniversalTime() == row.SourceTimestamp.ToUniversalTime() && old.Row.SemanticJson == row.SemanticJson;
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta && !same)
                            throw new InvalidOperationException("Same-version unsealed delta conflicts with source evidence.");
                        if (!same && entry.Origin <= old.Origin) throw new InvalidOperationException("Conflicting same-version sealed source facets.");
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta || entry.Origin < old.Origin) continue;
                    }
                }
                rows[key] = (row, entry.Origin);
            }
        }
    }
}

/// <summary>Reads only own fixed-epoch reference rows. Does not fabricate progress or register a generation verifier.</summary>
public sealed class PurchasingCommonActualProjectionReader(IModuleStore<PurchasingCommonModule> store,
    IProjectionExecutionContext execution) : IOwnerActualProjectionReader
{
    public string Owner => "Purchasing.Common";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var scope = execution.Current;
        if (binding.ConsumerOwner != Owner || scope is null || scope.Owner != Owner || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.GenerationId != binding.GenerationId ||
            scope.TenantId != binding.TenantId || scope.OperationId != binding.OperationId || scope.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Canonical actual reads require the trusted readonly standby/all-company binding.");
        var rows = new List<CanonicalProjectionRow>();
        Guid? company = null; Guid? id = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = store.Query<PurchasingCatalogReference>().AsNoTracking().Where(x => x.TenantId == binding.TenantId && x.GenerationId == binding.GenerationId);
            if (company is not null)
            {
                var lastCompany = company.Value; var lastId = id!.Value;
                query = query.Where(x => x.CompanyId.CompareTo(lastCompany) > 0 || (x.CompanyId == lastCompany && x.Id.CompareTo(lastId) > 0));
            }
            var page = await query.OrderBy(x => x.CompanyId).ThenBy(x => x.Id).Take(100).ToListAsync(ct);
            foreach (var r in page)
            {
                ct.ThrowIfCancellationRequested();
                if (r.Kind is not ("Company" or "Currency" or "Uom") ||
                    (r.Kind == "Company" ? r.CompanyId == Guid.Empty || r.Id != r.CompanyId : r.CompanyId != Guid.Empty))
                    throw new InvalidOperationException("Invalid stored catalog facet/scope.");
                rows.Add(new(new(Owner, "Catalog:" + r.Kind, r.TenantId, r.CompanyId, r.Id), r.Version, r.ModifiedAt,
                    ProjectionCanonicalEvidence.StableJson(new { r.Kind, r.Code, r.Name, r.IsActive, r.IsDeleted })));
            }
            if (page.Count < 100) break;
            company = page[^1].CompanyId; id = page[^1].Id;
        }
        return ProjectionCanonicalEvidence.Summarize(binding, rows, ct);
    }
}
