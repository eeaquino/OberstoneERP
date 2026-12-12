using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Common.Setup;

/// <summary>Reads authoritative owned masters only. Caller owns the durable frozen transaction and writer identity.</summary>
public sealed class InventoryCommonFrozenReferenceExporter(IModuleStore<InventoryCommonModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Inventory.Common";
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(InventoryReferenceChangedV1) });

    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(writer);
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty ||
            request.TenantId == Guid.Empty || request.GenerationId == Guid.Empty || request.ClaimNumber <= 0 || request.ChunkSize is < 1 or > 100)
            throw new ApiException(422, "InvalidFrozenExport", "A trusted, correctly owned frozen export identity and chunk size 1..100 are required.");
        await Page(store.Query<UnitOfMeasure>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<UnitOfMeasureConversion>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<Warehouse>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<StorageLocation>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<StorageBin>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
    }

    private async Task Page<T>(IQueryable<T> source, FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) where T : BaseEntity
    {
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = source.AsNoTracking();
            if (after is Guid cursor) query = query.Where(x => x.Id.CompareTo(cursor) > 0);
            var rows = await query.OrderBy(x => x.Id).Take(request.ChunkSize).ToListAsync(ct);
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                if (row.Id == Guid.Empty || row.Version <= 0)
                    throw new InvalidOperationException("Authoritative inventory master has an unknown identity/source version; backfill must precede export.");
                var fact = await Snapshot(row, request.TenantId, ct);
                await writer.WriteAsync(fact, $"{fact.Kind}/{row.Id:N}", row.Version, ct);
            }
            if (rows.Count < request.ChunkSize) break;
            after = rows[^1].Id;
        }
    }

    private async Task<InventoryReferenceChangedV1> Snapshot(BaseEntity e, Guid tenant, CancellationToken ct)
    {
        var company = Guid.Empty; string kind, code, name; bool active;
        Guid? site = null, warehouse = null, location = null, from = null, to = null, item = null;
        decimal? factor = null, weight = null, volume = null, quantity = null;
        int? uomClass = null, precision = null, binType = null, warehouseType = null, skus = null;
        switch (e)
        {
            case UnitOfMeasure x:
                kind = "Uom"; code = x.Code; name = x.Name; active = x.IsActive; uomClass = (int)x.UomClass; precision = x.DecimalPlaces; break;
            case UnitOfMeasureConversion x:
                kind = "Conversion"; code = x.BaseUomId + "->" + x.TargetUomId; name = x.Description ?? "Conversion";
                active = x.IsActive; company = x.CompanyId; from = x.BaseUomId; to = x.TargetUomId; item = x.ItemId; factor = x.ConversionFactor; break;
            case Warehouse x:
                kind = "Warehouse"; code = x.Code; name = x.Name; active = x.IsActive; company = x.CompanyId; site = x.SiteId; warehouseType = (int)x.WarehouseType; break;
            case StorageLocation x:
                kind = "Location"; code = x.Code; name = x.Name ?? x.Code; active = x.IsActive; company = x.CompanyId; warehouse = x.WarehouseId;
                site = await ParentSite(tenant, x.CompanyId, x.WarehouseId, ct); break;
            case StorageBin x:
                kind = "Bin"; code = x.Code; name = x.Name ?? x.Code; active = x.IsActive; company = x.CompanyId; warehouse = x.WarehouseId; location = x.StorageLocationId;
                site = await ParentSite(tenant, x.CompanyId, x.WarehouseId, ct); binType = (int)x.BinType;
                weight = x.MaxWeightCapacity; volume = x.MaxVolumeCapacity; quantity = x.MaxItemQuantity; skus = x.MaxSkuCount; break;
            default: throw new InvalidOperationException("The source master is not in the frozen inventory contract manifest.");
        }
        return new InventoryReferenceChangedV1
        {
            EventId = Guid.Empty, Timestamp = new DateTimeOffset(DateTime.SpecifyKind(e.DeletedAt ?? e.ModifiedAt ?? e.CreatedAt, DateTimeKind.Utc)),
            TenantId = e.TenantId, CompanyId = company, Id = e.Id, Version = e.Version, Kind = kind,
            Code = code, Name = name, IsActive = active, IsDeleted = e.IsDeleted, SiteId = site, WarehouseId = warehouse,
            StorageLocationId = location, BaseUomId = from, TargetUomId = to, ItemId = item, ConversionFactor = factor,
            UomClass = uomClass, DecimalPlaces = precision, BinType = binType, WarehouseType = warehouseType,
            MaxWeightCapacity = weight, MaxVolumeCapacity = volume, MaxItemQuantity = quantity, MaxSkuCount = skus
        };
    }
    private async Task<Guid> ParentSite(Guid tenant, Guid company, Guid warehouse, CancellationToken ct)
    {
        var parent = await store.Query<Warehouse>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == tenant && x.CompanyId == company && x.Id == warehouse)
            .Select(x => new { x.SiteId, x.Version }).SingleOrDefaultAsync(ct);
        if (parent is null || parent.Version <= 0)
            throw new InvalidOperationException("Authoritative warehouse parent/source version is unknown; export cannot invent parent evidence.");
        return parent.SiteId;
    }
}
