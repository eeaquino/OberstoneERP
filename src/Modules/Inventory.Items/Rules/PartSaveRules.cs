using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartSaveRules
{
    internal static void Apply(PartSetupService parts, Item item, PartSave body)
    {
        var code = Code(body.PartNumber, "partNumber");
        Error(parts.NumberReserved(code, item.Id), "DuplicatePartNumber", "partNumber", "Number already reserved.");
        Error(!parts.Groups.Any(x => x.Id == body.ItemGroupId), "ReferenceNotReady", "itemGroupId",
            "An owned group in the current scope is required; external catalog references may remain unresolved in drafts.");
        if (!string.IsNullOrEmpty(item.ItemNumber) && item.ItemNumber.ToUpperInvariant() != code)
            throw new ApiException(409, "ImmutablePartNumber",
                "Part numbers remain reserved for historical identity; clone to create a new number.", "partNumber");

        var serial = EnumValue<SerialTrackingLevel>(body.SerialTracking, "serialTracking");
        var lot = EnumValue<LotTrackingLevel>(body.LotTracking, "lotTracking");
        var revision = EnumValue<RevisionControlMode>(body.RevisionControl, "revisionControl");
        if (!item.IsSetupManaged || item.HasBeenActivated || item.SetupStatus != PartSetupStatus.Draft ||
            parts.Methods(item.Id).Any(x => x.HasReleasedSnapshot))
        {
            if (item.BaseUomId != body.BaseUomId || item.SerialTracking != serial ||
                item.LotTracking != lot || item.RevisionControl != revision)
                throw new ApiException(409, "UsageEvidenceRequired",
                    "Controlled identity/tracking change requires owner inventory-use evidence.", "baseUomId");
        }

        var type = EnumValue<ItemType>(body.ItemType, "itemType");
        var product = EnumValue<ItemProductType>(body.ProductType, "productType");
        Error(product != ItemProductType.Stock && (serial != SerialTrackingLevel.None || lot != LotTrackingLevel.None),
            "IncompatibleTracking", "productType", "Serial and lot tracking require stock classification.");
        Error(product != ItemProductType.Stock && body.IsShelfLifeControlled, "StockPolicyNotApplicable",
            "isShelfLifeControlled", "Non-stock/service classifications cannot enable inventory shelf-life policy.");
        Error(type == ItemType.Service && product != ItemProductType.Service, "IncompatibleClassification",
            "productType", "Service items must use Service product type.");
        Error(body.ShelfLifeDays <= 0, "PositiveRequired", "shelfLifeDays", "Shelf life must be positive when supplied.");
        if (serial != SerialTrackingLevel.None)
        {
            Error(body.MinimumOrderQuantity is { } minimum && decimal.Truncate(minimum) != minimum,
                "IntegralRequired", "minimumOrderQuantity", "Serial quantities must be integral.");
            Error(body.OrderMultipleQuantity is { } multiple && decimal.Truncate(multiple) != multiple,
                "IntegralRequired", "orderMultipleQuantity", "Serial quantities must be integral.");
        }
        Error(body.MinimumOrderQuantity < 0, "NonnegativeRequired", "minimumOrderQuantity", "Quantity cannot be negative.");
        Error(body.OrderMultipleQuantity <= 0, "PositiveRequired", "orderMultipleQuantity", "Multiple must be positive.");
        Error(body.ProcurementLeadTimeDays < 0, "NonnegativeRequired", "procurementLeadTimeDays", "Lead time cannot be negative.");
        Precision(body.MinimumOrderQuantity, "minimumOrderQuantity", 4, 100000000000000m);
        Precision(body.OrderMultipleQuantity, "orderMultipleQuantity", 4, 100000000000000m);
        Precision(body.NetWeight, "netWeight", 4, 100000000m);
        Precision(body.GrossWeight, "grossWeight", 4, 100000000m);
        Precision(body.Volume, "volume", 6, 1000000m);
        Error(body.NetWeight < 0 || body.GrossWeight < 0, "NonnegativeRequired", "netWeight", "Weights must be nonnegative.");
        Error(body.GrossWeight < body.NetWeight, "InvalidWeight", "grossWeight", "Gross weight cannot be less than net weight.");
        Error(body.Volume < 0, "NonnegativeRequired", "volume", "Volume must be nonnegative.");
        var country = Text(body.CountryOfOrigin, "countryOfOrigin", 2).ToUpperInvariant();
        Error(country.Length != 0 && (country.Length != 2 || country.Any(x => x < 'A' || x > 'Z')),
            "InvalidCountryCode", "countryOfOrigin", "Use an ISO two-letter country code.");

        item.NetWeight = body.NetWeight;
        item.GrossWeight = body.GrossWeight;
        item.Volume = body.Volume;
        item.CommodityCode = Text(body.CommodityCode, "commodityCode", 20);
        item.CountryOfOrigin = country;
        item.DangerousGoodsCode = Text(body.DangerousGoodsCode, "dangerousGoodsCode", 10);
        item.ItemNumber = code;
        item.Name = Text(body.Name, "name", 200, true);
        item.Description = Text(body.Description, "description", 1000);
        item.SearchKeywords = Text(body.SearchKeywords, "searchKeywords", 500);
        item.ItemGroupId = body.ItemGroupId;
        item.ProductFamilyId = body.ProductFamilyId;
        item.BaseUomId = body.BaseUomId;
        item.PurchaseUomId = body.PurchaseUomId;
        item.SalesUomId = body.SalesUomId;
        item.ProductionUomId = body.ProductionUomId;
        item.ItemType = type;
        item.ProductType = product;
        item.SerialTracking = serial;
        item.LotTracking = lot;
        item.RevisionControl = revision;
        item.IsShelfLifeControlled = body.IsShelfLifeControlled;
        item.ShelfLifeDays = body.ShelfLifeDays;
        item.MinimumOrderQuantity = body.MinimumOrderQuantity;
        item.OrderMultipleQuantity = body.OrderMultipleQuantity;
        item.ProcurementLeadTimeDays = body.ProcurementLeadTimeDays;
    }
}
