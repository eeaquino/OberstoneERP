using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Purchasing.Common.Setup;

/// <summary>Authoritative source-only export. The coordinator, not this reader, holds the freeze/gate.</summary>
public sealed class PurchasingFrozenReferenceExporter(IModuleStore<PurchasingCommonModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Purchasing.Common";
    public IReadOnlyCollection<Type> ContractTypes { get; } = [typeof(SupplierReferenceChangedV1), typeof(SupplierServiceReferenceChangedV1)];
    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
    {
        if (request.TenantId == Guid.Empty || request.Owner != Owner || request.ChunkSize is < 1 or > 100)
            throw new InvalidOperationException("Invalid frozen owner/tenant/chunk request.");
        ArgumentNullException.ThrowIfNull(writer);
        ct.ThrowIfCancellationRequested();
        await Export<SupplySupplier>(request, writer, ct);
        await Export<SupplierService>(request, writer, ct);
    }
    private async Task Export<T>(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) where T : SetupEntity
    {
        Guid? last = null;
        while (true)
        {
            var query = store.Query<T>().IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == request.TenantId);
            if (last.HasValue) { var cursor = last.Value; query = query.Where(x => x.Id.CompareTo(cursor) > 0); }
            var rows = await query.OrderBy(x => x.Id).Take(request.ChunkSize).ToListAsync(ct);
            if (rows.Count == 0) return;
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                if (row.Id == Guid.Empty || row.Version <= 0) throw new InvalidOperationException("Unknown authoritative source identity/version.");
                var timestamp = (row.ModifiedAt == default ? row.CreatedAt : row.ModifiedAt).ToUniversalTime();
                IIntegrationEvent fact = row switch
                {
                    SupplySupplier x => new SupplierReferenceChangedV1 { EventId = Guid.Empty, Timestamp = timestamp, TenantId = x.TenantId, CompanyId = x.CompanyId, Id = x.Id, Version = x.Version, Code = x.Code, Name = x.Name, Status = x.Status, IsActive = x.IsActive, IsDeleted = x.IsDeleted },
                    SupplierService x => new SupplierServiceReferenceChangedV1 { EventId = Guid.Empty, Timestamp = timestamp, TenantId = x.TenantId, CompanyId = x.CompanyId, Id = x.Id, Version = x.Version, Code = x.Code, Name = x.Name, Status = x.Status, IsActive = x.IsActive, IsDeleted = x.IsDeleted, SupplierId = x.SupplierId, ServiceType = x.ServiceType, CurrencyId = x.CurrencyId, ServiceUomId = x.ServiceUomId, UnitPrice = x.UnitPrice, EffectiveFrom = x.EffectiveFrom, EffectiveTo = x.EffectiveTo, PricingBasis = "UnitService" },
                    _ => throw new InvalidOperationException("Unsupported authoritative purchasing stream.")
                };
                await writer.WriteAsync(fact, typeof(T).Name + "/" + row.Id.ToString("N"), row.Version, ct);
            }
            last = rows[^1].Id;
        }
    }
}
