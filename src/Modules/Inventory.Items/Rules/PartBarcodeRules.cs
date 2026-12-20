using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartBarcodeRules
{
    internal static bool HasFractionalSerialQuantity(Item part, decimal? quantity) =>
        part.SerialTracking != SerialTrackingLevel.None && quantity is decimal value && decimal.Truncate(value) != value;

    internal static void Apply(PartSetupService parts, Item part, ItemBarcode row, BarcodeSave body)
    {
        var code = Text(body.Barcode, "barcode", 100, true);
        Error(parts.Barcodes.Any(x => x.Id != row.Id && x.Barcode == code), "DuplicateBarcode", "barcode", "Barcode already reserved.");
        Precision(body.Quantity, "quantity", 4, 100000000000000m);
        Error(body.Quantity <= 0, "PositiveRequired", "quantity", "Quantity must be positive.");
        Error(HasFractionalSerialQuantity(part, body.Quantity), "IntegralRequired", "quantity", "Serial quantities must be integral.");
        Error(body.IsPrimary && body.IsActive && parts.Barcodes.Any(x => x.ItemId == part.Id && x.Id != row.Id && x.IsPrimary && x.IsActive),
            "DuplicatePrimary", "isPrimary", "Only one active primary barcode.");
        if (part.SetupStatus == PartSetupStatus.Active && body.IsActive && body.UomId is Guid id)
        {
            var issues = new List<ValidationIssue>();
            parts.Ref(issues, id, "Uom", "uomId");
            if (issues.Count > 0) throw new ApiException(422, issues[0].Code, issues[0].Message, issues[0].Field);
        }

        row.Barcode = code;
        row.BarcodeType = EnumValue<BarcodeType>(body.BarcodeType, "barcodeType");
        row.Quantity = body.Quantity;
        row.UomId = body.UomId;
        row.IsPrimary = body.IsPrimary;
        row.IsActive = body.IsActive;
        row.Description = Text(body.Description, "description", 200);
    }
}
