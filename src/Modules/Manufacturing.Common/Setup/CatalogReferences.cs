using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed class ManufacturingScopeReference : ProjectionEntity
{
    public string Kind { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDeleted { get; set; }
    public string? TimeZoneId { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
}
public sealed class ManufacturingUomReference : ProjectionEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDeleted { get; set; }
    public int? UomClass { get; set; }
    public int? DecimalPlaces { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
}
// Full snapshots only: no secondary effects. Version-guarded upsert is durably idempotent.
public sealed class ManufacturingScopeReferenceHandler(IModuleStore<ManufacturingCommonModule> store, IProjectionExecutionContext? context = null) : IIntegrationEventHandler<ScopeReferenceChangedV1>
{
    public Task HandleAsync(ScopeReferenceChangedV1 m, CancellationToken ct = default)
    {
        if (m.EventId == Guid.Empty || m.TenantId == Guid.Empty || m.CompanyId == Guid.Empty || m.Id == Guid.Empty || m.Version < 1 || m.Kind is not ("Company" or "Site") || (m.Kind == "Company" && m.Id != m.CompanyId)) throw new InvalidOperationException("Invalid scope snapshot.");
        return store.WriteAsync(async token =>
        {
            var r = await store.Query<ManufacturingScopeReference>().SingleOrDefaultAsync(x => x.Id == m.Id, token);
            if (r != null && (r.TenantId != m.TenantId || r.CompanyId != m.CompanyId || r.Kind != m.Kind)) throw new InvalidOperationException("Scope identity cannot move.");
            if (r != null && (r.Version > m.Version || (r.Version == m.Version && !ProjectionSourceGuards.AllowEqualVersionCorrection(context, "Manufacturing.Common", m)))) return false;
            if (r == null) { r = new() { Id = m.Id, TenantId = m.TenantId, CompanyId = m.CompanyId, Kind = m.Kind }; store.Add(r); }
            r.Code = m.Code; r.Name = m.Name; r.IsActive = m.IsActive; r.IsDeleted = m.IsDeleted; r.TimeZoneId = m.TimeZoneId; r.Version = m.Version; r.ModifiedAt = m.Timestamp; r.ObservedAt = DateTimeOffset.UtcNow;
            await store.SaveChangesAsync(token); return true;
        }, ct);
    }
}
public sealed class ManufacturingUomReferenceHandler(IModuleStore<ManufacturingCommonModule> store, IProjectionExecutionContext? context = null) : IIntegrationEventHandler<InventoryReferenceChangedV1>
{
    public Task HandleAsync(InventoryReferenceChangedV1 m, CancellationToken ct = default)
    {
        if (m.Kind != "Uom") return Task.CompletedTask;
        if (m.EventId == Guid.Empty || m.TenantId == Guid.Empty || m.CompanyId != Guid.Empty || m.Id == Guid.Empty || m.Version < 1) throw new InvalidOperationException("Invalid tenant-global UOM snapshot.");
        return store.WriteAsync(async token =>
        {
            var r = await store.Query<ManufacturingUomReference>().SingleOrDefaultAsync(x => x.Id == m.Id, token);
            if (r != null && r.TenantId != m.TenantId) throw new InvalidOperationException("UOM identity cannot move.");
            if (r != null && (r.Version > m.Version || (r.Version == m.Version && !ProjectionSourceGuards.AllowEqualVersionCorrection(context, "Manufacturing.Common", m)))) return false;
            if (r == null) { r = new() { Id = m.Id, TenantId = m.TenantId, CompanyId = Guid.Empty }; store.Add(r); }
            r.Code = m.Code; r.Name = m.Name; r.IsActive = m.IsActive; r.IsDeleted = m.IsDeleted; r.UomClass = m.UomClass; r.DecimalPlaces = m.DecimalPlaces; r.Version = m.Version; r.ModifiedAt = m.Timestamp; r.ObservedAt = DateTimeOffset.UtcNow;
            await store.SaveChangesAsync(token); return true;
        }, ct);
    }
}
