using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed class ManufacturingCurrencyReference : ProjectionEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Symbol { get; set; }
    public int? DecimalPlaces { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
}
/// <summary>Monotonic tenant-global full snapshot, no incremental side effects; retained inactive/tombstone versions.</summary>
public sealed class ManufacturingCurrencyReferenceHandler(IModuleStore<ManufacturingCommonModule> store, IProjectionExecutionContext? context = null) : IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
    public Task HandleAsync(BootstrapReferenceChangedV1 m, CancellationToken ct = default)
    {
        if (m.Kind != "Currency") return Task.CompletedTask;
        if (m.EventId == Guid.Empty || m.TenantId == Guid.Empty || m.CompanyId != Guid.Empty || m.Id == Guid.Empty || m.Version < 1 || string.IsNullOrWhiteSpace(m.Code) || m.Code.Length > 20 || m.Name.Length > 200 || m.DecimalPlaces is < 0 or > 6) throw new InvalidOperationException("Invalid tenant-global currency snapshot.");
        return store.WriteAsync(async token =>
        {
            var r = await store.Query<ManufacturingCurrencyReference>().SingleOrDefaultAsync(x => x.Id == m.Id, token);
            if (r != null && (r.TenantId != m.TenantId || r.CompanyId != Guid.Empty)) throw new InvalidOperationException("Currency identity scope cannot move.");
            if (r != null && (r.Version > m.Version || (r.Version == m.Version && !ProjectionSourceGuards.AllowEqualVersionCorrection(context, "Manufacturing.Common", m)))) return false;
            if (r == null) { r = new() { Id = m.Id, TenantId = m.TenantId, CompanyId = Guid.Empty }; store.Add(r); }
            r.Code = m.Code; r.Name = m.Name; r.Symbol = m.Symbol; r.DecimalPlaces = m.DecimalPlaces; r.IsActive = m.IsActive; r.IsDeleted = m.IsDeleted; r.Version = m.Version; r.ModifiedAt = m.Timestamp; r.ObservedAt = DateTimeOffset.UtcNow;
            await store.SaveChangesAsync(token); return true;
        }, ct);
    }
}
