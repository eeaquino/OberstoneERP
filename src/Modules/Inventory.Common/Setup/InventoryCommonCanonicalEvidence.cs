using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Common.Setup;

/// <summary>Pure reconstruction from trusted publisher facts. No store, handler, receipt or observed projection is consulted.</summary>
public sealed class InventoryCommonExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public string Owner => "Inventory.Common";
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[]
    {
        new ProjectionSourceContract("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, "Scope"),
        new ProjectionSourceContract("Inventory.Items", typeof(PartChangedV1).FullName!, "Part")
    });

    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default)
    {
        dataset.Validate(); ct.ThrowIfCancellationRequested();
        if (dataset.Binding.ConsumerOwner != Owner || dataset.Sources.Count != Sources.Count ||
            !dataset.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal)))
            throw new InvalidOperationException("Inventory.Common requires its closed Scope and Part publisher manifest.");
        var rows = new Dictionary<(string Alias, Guid Company, Guid Id), (CanonicalProjectionRow Row, ProjectionFactOrigin Origin)>();
        await Read<ScopeReferenceChangedV1>("Scope", m =>
        {
            Audit(m.EventId, m.TenantId, m.Id, m.Version, m.Timestamp);
            if (m.Kind is not ("Company" or "Site")) return null; // No invented Tenant/Currency projection facets.
            if (m.CompanyId == Guid.Empty || (m.Kind == "Company" && m.Id != m.CompanyId)) throw new InvalidOperationException("Invalid scope identity.");
            return Row("Scope:" + m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp,
                new { m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted, m.TimeZoneId });
        });
        await Read<PartChangedV1>("Part", m =>
        {
            Audit(m.EventId, m.TenantId, m.Id, m.Version, m.Timestamp);
            if (m.CompanyId == Guid.Empty || m.BaseUomId == Guid.Empty) throw new InvalidOperationException("Invalid part identity or base Uom.");
            return Row("Part", m.CompanyId, m.Id, m.Version, m.Timestamp,
                new { m.PartNumber, m.BaseUomId, m.SetupStatus, m.IsActive });
        });
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding, rows.Values.Select(x => x.Row), ct);

        CanonicalProjectionRow Row<T>(string kind, Guid company, Guid id, long version, DateTimeOffset timestamp, T fields) =>
            new(new(Owner, kind, dataset.Binding.TenantId, company, id), version, timestamp, ProjectionCanonicalEvidence.StableJson(fields));
        void Audit(Guid eventId, Guid tenant, Guid id, long version, DateTimeOffset timestamp)
        {
            if (eventId == Guid.Empty || tenant != dataset.Binding.TenantId || id == Guid.Empty || version < 1 || timestamp == default)
                throw new InvalidOperationException("Source fact identity/version/audit does not bind to the dataset.");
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
                var key = (alias, row.Key.CompanyId, row.Key.Id);
                if (rows.TryGetValue(key, out var old))
                {
                    if (old.Row.Key != row.Key) throw new InvalidOperationException("Source identity cannot move between projection facets.");
                    if (row.SourceVersion < old.Row.SourceVersion) continue;
                    if (row.SourceVersion == old.Row.SourceVersion)
                    {
                        var same = old.Row.SourceTimestamp.ToUniversalTime() == row.SourceTimestamp.ToUniversalTime() && old.Row.SemanticJson == row.SemanticJson;
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta && !same)
                            throw new InvalidOperationException("Same-version unsealed delta conflicts with canonical source evidence.");
                        // Equal-version derived sealed reconciliation explicitly supersedes authoritative sealed facts.
                        // Equal-version conflicts within one seal phase are collisions, not arbitrary last-writer wins.
                        if (!same && entry.Origin <= old.Origin) throw new InvalidOperationException("Conflicting same-version sealed source facets.");
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta || entry.Origin < old.Origin) continue;
                    }
                }
                rows[key] = (row, entry.Origin);
            }
        }
    }
}

/// <summary>Reads only OWN reference rows under ROOT's trusted readonly fixed-generation/all-company scope.
/// It reports count/digest only: actual log progress requires the separate infrastructure SPI.</summary>
public sealed class InventoryCommonActualProjectionReader(IModuleStore<InventoryCommonModule> store,
    IProjectionExecutionContext execution) : IOwnerActualProjectionReader
{
    public string Owner => "Inventory.Common";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var scope = execution.Current;
        if (binding.ConsumerOwner != Owner || scope is null || scope.Owner != Owner || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.GenerationId != binding.GenerationId ||
            scope.TenantId != binding.TenantId || scope.OperationId != binding.OperationId || scope.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Canonical actual reads require the trusted readonly standby/all-company binding.");
        var rows = new List<CanonicalProjectionRow>();
        await Read<InventoryScopeReference>(r =>
        {
            if (r.Kind is not ("Company" or "Site") || r.CompanyId == Guid.Empty || (r.Kind == "Company" && r.Id != r.CompanyId))
                throw new InvalidOperationException("Invalid stored scope facet.");
            return new(new(Owner, "Scope:" + r.Kind, r.TenantId, r.CompanyId, r.Id), r.Version, r.ModifiedAt,
                ProjectionCanonicalEvidence.StableJson(new { r.Kind, r.Code, r.Name, r.IsActive, r.IsDeleted, r.TimeZoneId }));
        });
        await Read<InventoryPartReference>(r =>
        {
            if (r.CompanyId == Guid.Empty || r.BaseUomId == Guid.Empty) throw new InvalidOperationException("Invalid stored part identity.");
            return new(new(Owner, "Part", r.TenantId, r.CompanyId, r.Id), r.Version, r.ModifiedAt,
                ProjectionCanonicalEvidence.StableJson(new { r.PartNumber, r.BaseUomId, r.SetupStatus, r.IsActive }));
        });
        return ProjectionCanonicalEvidence.Summarize(binding, rows, ct);

        async Task Read<T>(Func<T, CanonicalProjectionRow> map) where T : ProjectionEntity
        {
            Guid? company = null; Guid? id = null;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var query = store.Query<T>().AsNoTracking().Where(x => x.TenantId == binding.TenantId && x.GenerationId == binding.GenerationId);
                if (company is not null)
                {
                    var lastCompany = company.Value; var lastId = id!.Value;
                    query = query.Where(x => x.CompanyId.CompareTo(lastCompany) > 0 || (x.CompanyId == lastCompany && x.Id.CompareTo(lastId) > 0));
                }
                var page = await query.OrderBy(x => x.CompanyId).ThenBy(x => x.Id).Take(100).ToListAsync(ct);
                foreach (var row in page) { ct.ThrowIfCancellationRequested(); rows.Add(map(row)); }
                if (page.Count < 100) break;
                company = page[^1].CompanyId; id = page[^1].Id;
            }
        }
    }
}
