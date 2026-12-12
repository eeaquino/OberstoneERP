using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Manufacturing.Routing;

/// <summary>Fact-only independent reconstruction of seven closed upstream contracts, never business/draft/cache reads.</summary>
public sealed class RoutingExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public string Owner => "Manufacturing.Routing";
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[]
    {
        new ProjectionSourceContract("Inventory.Items", typeof(PartChangedV1).FullName!, "Part"),
        new ProjectionSourceContract("Inventory.Items", typeof(RevisionReferenceChangedV1).FullName!, "Revision"),
        new ProjectionSourceContract("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, "Scope"),
        new ProjectionSourceContract("Inventory.Common", typeof(InventoryReferenceChangedV1).FullName!, "Inventory"),
        new ProjectionSourceContract("Manufacturing.Common", typeof(ManufacturingReferenceChangedV1).FullName!, "Manufacturing"),
        new ProjectionSourceContract("Purchasing.Common", typeof(SupplierReferenceChangedV1).FullName!, "Supplier"),
        new ProjectionSourceContract("Purchasing.Common", typeof(SupplierServiceReferenceChangedV1).FullName!, "SupplierService")
    });
    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default)
    {
        dataset.Validate(); ct.ThrowIfCancellationRequested();
        if (dataset.Binding.ConsumerOwner != Owner || dataset.Sources.Count != Sources.Count ||
            !dataset.Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x => x.SourceAlias, StringComparer.Ordinal)))
            throw new InvalidOperationException("Routing requires its exact closed seven-contract publisher manifest.");
        var rows = new Dictionary<(string Owner, string Kind, Guid Company, Guid Source), (CanonicalProjectionRow Row, ProjectionFactOrigin Origin)>();
        await Read<PartChangedV1>("Part", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Items", "Part", m.PartNumber, m.Name, m.IsActive));
        await Read<RevisionReferenceChangedV1>("Revision", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Items", "Revision", m.RevisionCode, m.RevisionCode, m.IsActive));
        await Read<ScopeReferenceChangedV1>("Scope", m =>
        {
            if (m.CompanyId == Guid.Empty || m.Kind is not ("Company" or "Site") || m.Kind == "Company" && m.Id != m.CompanyId)
                throw new InvalidOperationException("Invalid company-local scope identity.");
            return Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Scope", m.Kind, m.Code, m.Name, m.IsActive && !m.IsDeleted);
        });
        await Read<InventoryReferenceChangedV1>("Inventory", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Inventory", m.Kind, m.Code, m.Name, m.IsActive && !m.IsDeleted));
        await Read<ManufacturingReferenceChangedV1>("Manufacturing", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Manufacturing", m.Kind, m.Code, m.Name, m.IsActive && !m.IsDeleted));
        await Read<SupplierReferenceChangedV1>("Supplier", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Purchasing", "Supplier", m.Code, m.Name, m.IsActive && !m.IsDeleted));
        await Read<SupplierServiceReferenceChangedV1>("SupplierService", m => Map(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Purchasing", "SupplierService", m.Code, m.Name, m.IsActive && !m.IsDeleted));
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding, rows.Values.Select(x => x.Row), ct);

        CanonicalProjectionRow Map<T>(T message, Guid tenant, Guid company, Guid id, long version, string owner, string kind, string code, string name, bool active) where T : IIntegrationEvent
        {
            if (message.EventId == Guid.Empty || tenant != dataset.Binding.TenantId || id == Guid.Empty || version < 1 || message.Timestamp == default || string.IsNullOrWhiteSpace(kind))
                throw new InvalidOperationException("Publisher source identity/version/audit does not bind to the dataset.");
            // Snapshot remains original publisher data (including status, economics, membership and exact source pins).
            // No handler, business routing, release recipe or downstream eligibility engine is invoked here.
            var snapshot = RoutingCanonicalSnapshot.Fields(JsonSerializer.SerializeToElement(message));
            return new(new(Owner, owner + ":" + kind, tenant, company, id), version, message.Timestamp,
                ProjectionCanonicalEvidence.StableJson(new { Owner = owner, Kind = kind, Code = code, Name = name, IsActive = active, Version = version, Snapshot = snapshot }));
        }
        async Task Read<T>(string alias, Func<T, CanonicalProjectionRow> map) where T : class, IIntegrationEvent
        {
            var phase = ProjectionFactOrigin.AuthoritativeFrozen; long position = -1;
            await foreach (var entry in facts.ReadAsync<T>(dataset, ct).WithCancellation(ct))
            {
                ct.ThrowIfCancellationRequested();
                if (!Enum.IsDefined(entry.Origin) || entry.Origin < phase || entry.SourceAlias != alias || entry.Position < 0 ||
                    (entry.Origin == phase && entry.Position <= position) ||
                    (entry.Origin == ProjectionFactOrigin.PostFreezeDelta ?
                        entry.SealId != Guid.Empty || entry.Position <= dataset.FrozenHead || entry.Position > dataset.Binding.Head : entry.SealId == Guid.Empty) ||
                    !RebuildProofs.IsDigest(entry.PayloadDigest) || entry.PayloadDigest != Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))
                    throw new InvalidOperationException("Unsealed, unordered, conflicting or unbounded publisher evidence.");
                phase = entry.Origin; position = entry.Position;
                var row = map(entry.Fact);
                var split = row.Key.ProjectionKind.IndexOf(':');
                var key = (row.Key.ProjectionKind[..split], row.Key.ProjectionKind[(split + 1)..], row.Key.CompanyId, row.Key.Id);
                if (rows.TryGetValue(key, out var old))
                {
                    if (row.SourceVersion < old.Row.SourceVersion) continue;
                    if (row.SourceVersion == old.Row.SourceVersion)
                    {
                        var same = row.SourceTimestamp.ToUniversalTime() == old.Row.SourceTimestamp.ToUniversalTime() && row.SemanticJson == old.Row.SemanticJson;
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta && !same)
                            throw new InvalidOperationException("Same-version unsealed delta cannot force canonical correction.");
                        if (!same && entry.Origin <= old.Origin) throw new InvalidOperationException("Same-phase equal-version source collision.");
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta || entry.Origin < old.Origin) continue;
                    }
                }
                rows[key] = (row, entry.Origin);
            }
        }
    }
}

/// <summary>Actual own foreign references only; no receipts, business routing rows or fabricated log-progress proof.</summary>
public sealed class RoutingActualProjectionReader(IModuleStore<RoutingModule> store, IProjectionExecutionContext execution) : IOwnerActualProjectionReader
{
    public string Owner => "Manufacturing.Routing";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var scope = execution.Current;
        if (binding.ConsumerOwner != Owner || scope is null || scope.Owner != Owner || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.GenerationId != binding.GenerationId || scope.TenantId != binding.TenantId ||
            scope.OperationId != binding.OperationId || scope.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Actual Routing evidence requires its trusted readonly new-epoch all-company binding.");
        var rows = new List<CanonicalProjectionRow>(); Guid? company = null; Guid? id = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = store.Query<RoutingReference>().AsNoTracking().Where(x => x.TenantId == binding.TenantId && x.GenerationId == binding.GenerationId);
            if (company is Guid lastCompany)
            {
                var lastId = id!.Value;
                query = query.Where(x => x.CompanyId.CompareTo(lastCompany) > 0 || x.CompanyId == lastCompany && x.Id.CompareTo(lastId) > 0);
            }
            var page = await query.OrderBy(x => x.CompanyId).ThenBy(x => x.Id).Take(100).ToArrayAsync(ct);
            foreach (var row in page)
            {
                ct.ThrowIfCancellationRequested();
                if (row.SourceId == Guid.Empty || string.IsNullOrWhiteSpace(row.Kind) || row.Owner is not ("Items" or "Scope" or "Inventory" or "Manufacturing" or "Purchasing"))
                    throw new InvalidOperationException("Invalid stored source identity or foreign owner.");
                using var json = JsonDocument.Parse(row.Json);
                var snapshot = RoutingCanonicalSnapshot.Fields(json.RootElement);
                rows.Add(new(new(Owner, row.Owner + ":" + row.Kind, row.TenantId, row.CompanyId, row.SourceId), row.SourceVersion, row.SourceTimestamp,
                    ProjectionCanonicalEvidence.StableJson(new { row.Owner, row.Kind, row.Code, row.Name, row.IsActive, row.Version, Snapshot = snapshot })));
            }
            if (page.Length < 100) break;
            company = page[^1].CompanyId; id = page[^1].Id;
        }
        return ProjectionCanonicalEvidence.Summarize(binding, rows, ct);
    }
}

internal static class RoutingCanonicalSnapshot
{
    internal static Dictionary<string, JsonElement> Fields(JsonElement snapshot)
    {
        if (snapshot.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Original publisher snapshot must be a JSON object.");
        return snapshot.EnumerateObject().Where(x => x.Name is not ("EventId" or "CorrelationId" or "CausationId" or "Timestamp"))
            .ToDictionary(x => x.Name, x => x.Value.Clone(), StringComparer.Ordinal);
    }
}
