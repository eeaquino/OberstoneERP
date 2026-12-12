using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.Controlling;

/// <summary>Independent direct reconstruction from publisher facts; no store, handlers or receipts.</summary>
public sealed class ControllingExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public string Owner => "Finance.Controlling";
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[] {
        new ProjectionSourceContract("Finance.Common", typeof(ScopeReferenceChangedV1).FullName!, "Scope"),
        new ProjectionSourceContract("Finance.Common", typeof(BootstrapReferenceChangedV1).FullName!, "Bootstrap")
    });
    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default)
    {
        dataset.Validate(); ct.ThrowIfCancellationRequested();
        if (dataset.Binding.ConsumerOwner != Owner || Sources.Any(required => !dataset.Sources.Contains(required)) ||
            dataset.Sources.Any(s => Sources.Any(required => required.ContractName == s.ContractName && required != s)))
            throw new InvalidOperationException("Controlling requires its closed Finance.Common Scope/Bootstrap source aliases.");
        var rows = new Dictionary<(Guid Company, Guid Id), (CanonicalProjectionRow Row, ProjectionFactOrigin Origin)>();
        await Read<ScopeReferenceChangedV1>("Scope", m => {
            Audit(m);
            if (m.Kind is not ("Company" or "Site")) return null;
            if (m.CompanyId == Guid.Empty || (m.Kind == "Company" && m.Id != m.CompanyId)) throw new InvalidOperationException("Invalid scope source key.");
            return Row(m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp,
                new { m.Kind, m.Code, m.Name, m.CurrencyId, m.TimeZoneId, m.IsActive, m.IsDeleted });
        });
        await Read<BootstrapReferenceChangedV1>("Bootstrap", m => {
            Audit(m);
            if (m.Kind != "Currency") return null;
            if (m.CompanyId != Guid.Empty) throw new InvalidOperationException("Currency source must be tenant-global.");
            return Row(m.Kind, m.CompanyId, m.Id, m.Version, m.Timestamp,
                new { m.Kind, m.Code, m.Name, m.TimeZoneId, m.Locale, m.Symbol, m.DecimalPlaces, m.IsActive, m.IsDeleted });
        });
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding, rows.Values.Select(x => x.Row), ct);
        CanonicalProjectionRow Row<T>(string kind, Guid company, Guid id, long version, DateTimeOffset timestamp, T fields) =>
            new(new(Owner, kind, dataset.Binding.TenantId, company, id), version, timestamp, ProjectionCanonicalEvidence.StableJson(fields));
        void Audit(IIntegrationEvent message)
        {
            var (tenant, id, version) = message switch {
                ScopeReferenceChangedV1 s => (s.TenantId, s.Id, s.Version),
                BootstrapReferenceChangedV1 b => (b.TenantId, b.Id, b.Version),
                _ => throw new InvalidOperationException("Unregistered source contract.")
            };
            if (message.EventId == Guid.Empty || tenant != dataset.Binding.TenantId || id == Guid.Empty || version < 1 || message.Timestamp == default)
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
                    if (prior.Row.Key != row.Key) throw new InvalidOperationException("Reference identity crossed kind.");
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
}

/// <summary>Own bounded actual rows only. Does not establish log progress or advertise rebuild capability.</summary>
public sealed class ControllingActualProjectionReader(IModuleStore<FinanceControllingModule> store,
    IProjectionExecutionContext execution) : IOwnerActualProjectionReader
{
    public string Owner => "Finance.Controlling";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var scope = execution.Current;
        if (binding.ConsumerOwner != Owner || scope is null || scope.Owner != Owner || !scope.ReadOnly || !scope.FixedGeneration ||
            !scope.AllCompanies || scope.CompanyId != Guid.Empty || scope.GenerationId != binding.GenerationId || scope.TenantId != binding.TenantId ||
            scope.OperationId != binding.OperationId || scope.ClaimNumber != binding.ClaimNumber)
            throw new InvalidOperationException("Actual evidence requires trusted readonly fixed-generation all-company binding.");
        var rows = new List<CanonicalProjectionRow>(); Guid? company = null; Guid? id = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = store.Query<ControllingReference>().AsNoTracking().Where(x => x.TenantId == binding.TenantId && x.GenerationId == binding.GenerationId);
            if (company is Guid lastCompany && id is Guid lastId)
                query = query.Where(x => x.CompanyId.CompareTo(lastCompany) > 0 || (x.CompanyId == lastCompany && x.Id.CompareTo(lastId) > 0));
            var page = await query.OrderBy(x => x.CompanyId).ThenBy(x => x.Id).Take(100).ToArrayAsync(ct);
            foreach (var row in page)
            {
                ct.ThrowIfCancellationRequested();
                if (row.Kind is "Company" or "Site")
                {
                    var m = JsonSerializer.Deserialize<ScopeReferenceChangedV1>(row.SnapshotJson) ?? throw new InvalidOperationException("Missing source snapshot.");
                    Validate(row, m.EventId, m.TenantId, m.CompanyId, m.Id, m.Version, m.Timestamp, m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted, m.TimeZoneId);
                    if (row.CompanyId == Guid.Empty || (row.Kind == "Company" && row.Id != row.CompanyId) || row.CurrencyId != m.CurrencyId)
                        throw new InvalidOperationException("Invalid stored scope currency/identity facet.");
                    rows.Add(new(new(Owner, row.Kind, row.TenantId, row.CompanyId, row.Id), row.Version, row.SourceTimestamp,
                        ProjectionCanonicalEvidence.StableJson(new { row.Kind, row.Code, row.Name, row.CurrencyId, row.TimeZoneId, row.IsActive, row.IsDeleted })));
                }
                else if (row.Kind == "Currency")
                {
                    var m = JsonSerializer.Deserialize<BootstrapReferenceChangedV1>(row.SnapshotJson) ?? throw new InvalidOperationException("Missing source snapshot.");
                    Validate(row, m.EventId, m.TenantId, m.CompanyId, m.Id, m.Version, m.Timestamp, m.Kind, m.Code, m.Name, m.IsActive, m.IsDeleted, m.TimeZoneId);
                    if (row.CompanyId != Guid.Empty || row.CurrencyId is not null) throw new InvalidOperationException("Invalid stored global currency scope.");
                    rows.Add(new(new(Owner, row.Kind, row.TenantId, row.CompanyId, row.Id), row.Version, row.SourceTimestamp,
                        ProjectionCanonicalEvidence.StableJson(new { row.Kind, row.Code, row.Name, row.TimeZoneId, m.Locale, m.Symbol, m.DecimalPlaces, row.IsActive, row.IsDeleted })));
                }
                else throw new InvalidOperationException("Unsupported stored reference kind.");
            }
            if (page.Length < 100) break;
            company = page[^1].CompanyId; id = page[^1].Id;
        }
        return ProjectionCanonicalEvidence.Summarize(binding, rows, ct);
    }
    private static void Validate(ControllingReference row, Guid eventId, Guid tenant, Guid company, Guid id, long version,
        DateTimeOffset timestamp, string kind, string code, string name, bool active, bool deleted, string? zone)
    {
        if (eventId == Guid.Empty || row.TenantId != tenant || row.CompanyId != company || row.Id != id || row.Version != version ||
            row.SourceTimestamp == default || ProjectionCanonicalEvidence.StorageAuditPrecision(row.SourceTimestamp) != ProjectionCanonicalEvidence.StorageAuditPrecision(timestamp) || row.Kind != kind ||
            row.Code != code || row.Name != name || row.IsActive != active || row.IsDeleted != deleted || row.TimeZoneId != zone)
            throw new InvalidOperationException("Stored projection facets do not match their authoritative snapshot.");
    }
}
