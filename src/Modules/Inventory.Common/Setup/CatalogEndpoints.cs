namespace OberstoneERP.Modules.Inventory.Common.Setup;
public sealed class UomList(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class UomOptions(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"uoms";protected override bool IsOptions=>true;}
public sealed class UomDetail(InventoryCatalogService s):InventoryDetailEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class UomHydrate(InventoryCatalogService s):InventoryHydrateEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class UomMetadata(InventoryCatalogService s):InventoryMetadataEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class UomCreate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uoms";protected override bool Create=>true;}
public sealed class UomUpdate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class UomArchive(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uoms";protected override bool Archive=>true;}
public sealed class ConversionList(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class ConversionOptions(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"uom-conversions";protected override bool IsOptions=>true;}
public sealed class ConversionDetail(InventoryCatalogService s):InventoryDetailEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class ConversionHydrate(InventoryCatalogService s):InventoryHydrateEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class ConversionMetadata(InventoryCatalogService s):InventoryMetadataEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class ConversionCreate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uom-conversions";protected override bool Create=>true;}
public sealed class ConversionUpdate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class ConversionArchive(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"uom-conversions";protected override bool Archive=>true;}
public sealed class WarehouseList(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class WarehouseOptions(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"warehouses";protected override bool IsOptions=>true;}
public sealed class WarehouseDetail(InventoryCatalogService s):InventoryDetailEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class WarehouseHydrate(InventoryCatalogService s):InventoryHydrateEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class WarehouseMetadata(InventoryCatalogService s):InventoryMetadataEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class WarehouseCreate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"warehouses";protected override bool Create=>true;}
public sealed class WarehouseUpdate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class WarehouseArchive(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"warehouses";protected override bool Archive=>true;}
public sealed class LocationList(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class LocationOptions(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"storage-locations";protected override bool IsOptions=>true;}
public sealed class LocationDetail(InventoryCatalogService s):InventoryDetailEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class LocationHydrate(InventoryCatalogService s):InventoryHydrateEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class LocationMetadata(InventoryCatalogService s):InventoryMetadataEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class LocationCreate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"storage-locations";protected override bool Create=>true;}
public sealed class LocationUpdate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class LocationArchive(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"storage-locations";protected override bool Archive=>true;}
public sealed class BinList(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"bins";}
public sealed class BinOptions(InventoryCatalogService s):InventoryListEndpoint(s){protected override string Catalog=>"bins";protected override bool IsOptions=>true;}
public sealed class BinDetail(InventoryCatalogService s):InventoryDetailEndpoint(s){protected override string Catalog=>"bins";}
public sealed class BinHydrate(InventoryCatalogService s):InventoryHydrateEndpoint(s){protected override string Catalog=>"bins";}
public sealed class BinMetadata(InventoryCatalogService s):InventoryMetadataEndpoint(s){protected override string Catalog=>"bins";}
public sealed class BinCreate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"bins";protected override bool Create=>true;}
public sealed class BinUpdate(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"bins";}
public sealed class BinArchive(InventoryCatalogService s):InventorySaveEndpoint(s){protected override string Catalog=>"bins";protected override bool Archive=>true;}
