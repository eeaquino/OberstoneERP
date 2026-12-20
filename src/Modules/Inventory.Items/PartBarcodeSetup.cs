using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

public sealed partial class PartSetupService
{
    internal IQueryable<ItemBarcode> Barcodes => Scoped<ItemBarcode>().Where(x => x.CompanyId == scope.CompanyId);

    internal ItemBarcode Barcode(Guid partId, Guid id) => Barcodes.SingleOrDefault(x => x.ItemId == partId && x.Id == id)
        ?? throw new ApiException(404, "BarcodeNotFound", "Barcode not found.");

    internal BarcodeDto BarcodeDto(ItemBarcode row)
    {
        var issues = new List<ValidationIssue>();
        if (row.UomId is Guid id) Ref(issues, id, "Uom", "uomId");
        return new(row.Id, row.Version, row.ItemId,
            new(row.Barcode, row.BarcodeType.ToString(), row.Quantity, row.UomId, row.IsPrimary, row.IsActive, row.Description),
            new(issues.Count == 0, issues), row.UomId is Guid uom ? [Reference(uom, "Uom")] : []);
    }

    internal async Task<BarcodeDto> StageBarcodeAsync(Item part, ItemBarcode row, CancellationToken ct)
    {
        // Barcode maintenance advances the readiness version, not the setup lifecycle.
        Change(part);
        await store.SaveChangesAsync(ct);
        await Publish(part, ct);
        return BarcodeDto(row);
    }
}
