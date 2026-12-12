using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;

/// <summary>Independent direct source recipe. No store, projection, handler, receipt or readiness input.</summary>
public sealed class BomExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public string Owner => "Manufacturing.BillOfMaterials";
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[] {
        new ProjectionSourceContract("Inventory.Items", typeof(PartChangedV1).FullName!, "Part"),
        new ProjectionSourceContract("Inventory.Items", typeof(RevisionReferenceChangedV1).FullName!, "Revision"),
        new ProjectionSourceContract("Inventory.Common", typeof(InventoryReferenceChangedV1).FullName!, "Inventory"),
        new ProjectionSourceContract("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, "Scope")
    });
    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default)
    {
        dataset.Validate(); ct.ThrowIfCancellationRequested();
        if (dataset.Binding.ConsumerOwner != Owner || Sources.Any(required => !dataset.Sources.Contains(required)) ||
            dataset.Sources.Any(s => Sources.Any(required => required.ContractName == s.ContractName && required != s)))
            throw new InvalidOperationException("BOM requires its closed Part/Revision/Inventory/Scope source aliases.");
        var rows = new Dictionary<(Guid Company, Guid Id), (CanonicalProjectionRow Row, ProjectionFactOrigin Origin)>();
        await Read<PartChangedV1>("Part", m => {
            Audit(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Part");
            return Row(m.CompanyId, m.Id, m.Version, m.Timestamp, new Fields {
                Kind = "Part", Code = m.PartNumber, Name = m.Name, IsActive = m.IsActive && m.LifecycleStatus is not ("Discontinued" or "OnHold"),
                BaseUomId = m.BaseUomId, RevisionControl = m.RevisionControl, ItemType = m.ItemType, SerialTracking = m.SerialTracking, Status = m.SetupStatus });
        });
        await Read<RevisionReferenceChangedV1>("Revision", m => {
            Audit(m, m.TenantId, m.CompanyId, m.Id, m.Version, "Revision");
            return Row(m.CompanyId, m.Id, m.Version, m.Timestamp, new Fields {
                Kind = "Revision", Code = m.RevisionCode, IsActive = m.IsActive, PartId = m.PartId, PartVersion = m.PartVersion,
                Status = m.Status, EffectiveFrom = m.EffectiveFrom, EffectiveTo = m.EffectiveTo, IsDefault = m.IsDefault });
        });
        await Read<InventoryReferenceChangedV1>("Inventory", m => {
            if (m.Kind is not ("Uom" or "Conversion")) return null;
            Audit(m, m.TenantId, m.CompanyId, m.Id, m.Version, m.Kind);
            return Row(m.CompanyId, m.Id, m.Version, m.Timestamp, new Fields {
                Kind = m.Kind, Code = m.Code, Name = m.Name, IsActive = m.IsActive && !m.IsDeleted, BaseUomId = m.BaseUomId,
                TargetUomId = m.TargetUomId, PartId = m.ItemId, Factor = m.ConversionFactor.HasValue ? decimal.Parse(m.ConversionFactor.Value.ToString("G29", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) : null, UomClass = m.UomClass, DecimalPlaces = m.DecimalPlaces });
        });
        await Read<ScopeReferenceChangedV1>("Scope", m => {
            if (m.Kind is not ("Company" or "Site")) return null;
            Audit(m, m.TenantId, m.CompanyId, m.Id, m.Version, m.Kind);
            if (m.Kind == "Company" && m.Id != m.CompanyId) throw new InvalidOperationException("Company source identity mismatch.");
            return Row(m.CompanyId, m.Id, m.Version, m.Timestamp, new Fields {
                Kind = m.Kind, Code = m.Code, Name = m.Name, IsActive = m.IsActive && !m.IsDeleted });
        });
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding, rows.Values.Select(x => x.Row), ct);
        CanonicalProjectionRow Row(Guid company, Guid id, long version, DateTimeOffset timestamp, Fields fields) =>
            new(new(Owner, fields.Kind, dataset.Binding.TenantId, company, id), version, timestamp, ProjectionCanonicalEvidence.StableJson(fields));
        void Audit(IIntegrationEvent message, Guid tenant, Guid company, Guid id, long version, string kind)
        {
            if (message.EventId == Guid.Empty || tenant != dataset.Binding.TenantId || id == Guid.Empty || version < 1 || message.Timestamp == default ||
                (company == Guid.Empty && kind is not ("Uom" or "Conversion")))
                throw new InvalidOperationException("Source identity/version/audit does not bind to dataset.");
        }
        async Task Read<T>(string alias, Func<T, CanonicalProjectionRow?> map) where T : class, IIntegrationEvent
        {
            var phase = ProjectionFactOrigin.AuthoritativeFrozen; long position = -1;
            await foreach (var entry in facts.ReadAsync<T>(dataset, ct).WithCancellation(ct))
            {
                ct.ThrowIfCancellationRequested();
                if (!Enum.IsDefined(entry.Origin) || entry.Origin < phase || entry.SourceAlias != alias || entry.Position < 0 ||
                    (entry.Origin == phase && entry.Position <= position) ||
                    (entry.Origin == ProjectionFactOrigin.PostFreezeDelta ? entry.SealId != Guid.Empty || entry.Position <= dataset.FrozenHead ||
                        entry.Position > dataset.Binding.Head : entry.SealId == Guid.Empty) ||
                    !RebuildProofs.IsDigest(entry.PayloadDigest) || entry.PayloadDigest !=
                        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))
                    throw new InvalidOperationException("Unsealed, unordered, conflicting or unbounded publisher evidence.");
                phase = entry.Origin; position = entry.Position;
                var row = map(entry.Fact); if (row is null) continue;
                var key = (row.Key.CompanyId, row.Key.Id);
                if (rows.TryGetValue(key, out var prior))
                {
                    if (prior.Row.Key != row.Key) throw new InvalidOperationException("Physical reference identity crossed kind.");
                    if (row.SourceVersion < prior.Row.SourceVersion) continue;
                    if (row.SourceVersion == prior.Row.SourceVersion)
                    {
                        var same = row.SourceTimestamp.ToUniversalTime() == prior.Row.SourceTimestamp.ToUniversalTime() && row.SemanticJson == prior.Row.SemanticJson;
                        if (!same && entry.Origin == ProjectionFactOrigin.PostFreezeDelta) throw new InvalidOperationException("Equal-version unsealed delta conflicts.");
                        if (!same && entry.Origin <= prior.Origin) throw new InvalidOperationException("Conflicting same-phase sealed source.");
                        if (entry.Origin == ProjectionFactOrigin.PostFreezeDelta || entry.Origin < prior.Origin) continue;
                    }
                }
                rows[key] = (row, entry.Origin);
            }
        }
    }
    private sealed record Fields
    {
        public string Kind { get; init; } = "";
        public string Code { get; init; } = "";
        public string Name { get; init; } = "";
        public bool IsActive { get; init; }
        public Guid? PartId { get; init; }
        public long PartVersion { get; init; }
        public Guid? BaseUomId { get; init; }
        public Guid? TargetUomId { get; init; }
        public decimal? Factor { get; init; }
        public int? UomClass { get; init; }
        public int? DecimalPlaces { get; init; }
        public string Status { get; init; } = "";
        public string RevisionControl { get; init; } = "";
        public string ItemType { get; init; } = "";
        public string SerialTracking { get; init; } = "None";
        public DateOnly? EffectiveFrom { get; init; }
        public DateOnly? EffectiveTo { get; init; }
        public bool IsDefault { get; init; }
    }
}

/// <summary>Own physical reference state, bounded and scope-bound. No invented source event or progress proof.</summary>
public sealed class BomActualProjectionReader(IModuleStore<BillOfMaterialsModule> store,
    IProjectionExecutionContext execution) : IOwnerActualProjectionReader
{
    public string Owner => "Manufacturing.BillOfMaterials";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var scope = execution.Current;
        if (binding.ConsumerOwner != Owner || scope is null || scope.Owner != Owner || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.GenerationId != binding.GenerationId || scope.TenantId != binding.TenantId ||
            scope.OperationId != binding.OperationId || scope.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Actual BOM evidence requires trusted readonly fixed-generation all-company binding.");
        var rows = new List<CanonicalProjectionRow>(); Guid? company = null; Guid? id = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = store.Query<BomReference>().AsNoTracking().Where(x => x.TenantId == binding.TenantId && x.GenerationId == binding.GenerationId);
            if (company is Guid lastCompany && id is Guid lastId)
                query = query.Where(x => x.CompanyId.CompareTo(lastCompany) > 0 || (x.CompanyId == lastCompany && x.Id.CompareTo(lastId) > 0));
            var page = await query.OrderBy(x => x.CompanyId).ThenBy(x => x.Id).Take(100).ToArrayAsync(ct);
            foreach (var r in page)
            {
                ct.ThrowIfCancellationRequested();
                if (r.Kind is not ("Part" or "Revision" or "Uom" or "Conversion" or "Company" or "Site") ||
                    (r.CompanyId == Guid.Empty && r.Kind is not ("Uom" or "Conversion")) || (r.Kind == "Company" && r.Id != r.CompanyId))
                    throw new InvalidOperationException("Invalid stored BOM reference scope/kind.");
                rows.Add(new(new(Owner, r.Kind, r.TenantId, r.CompanyId, r.Id), r.SourceVersion, r.ObservedAt,
                    ProjectionCanonicalEvidence.StableJson(new { r.Kind, r.Code, r.Name, r.IsActive, r.PartId, r.PartVersion, r.BaseUomId,
                        r.TargetUomId, Factor = r.Factor.HasValue ? decimal.Parse(r.Factor.Value.ToString("G29", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) : (decimal?)null, r.UomClass, r.DecimalPlaces, r.Status, r.RevisionControl, r.ItemType, r.SerialTracking,
                        r.EffectiveFrom, r.EffectiveTo, r.IsDefault })));
            }
            if (page.Length < 100) break;
            company = page[^1].CompanyId; id = page[^1].Id;
        }
        return ProjectionCanonicalEvidence.Summarize(binding, rows, ct);
    }
}
