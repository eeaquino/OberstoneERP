using OberstoneERP.Modules.Manufacturing.Common.Entities;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed class WorkCenterList(ManufacturingCatalogService s) : CatalogListEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterSave(ManufacturingCatalogService s) : CatalogSaveEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterExport(ManufacturingCatalogService s) : CatalogExportEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; }
public sealed class WorkCenterOptions(ManufacturingCatalogService s) : CatalogListEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; protected override bool IsOptions => true; }
public sealed class WorkCenterCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; protected override bool Create => true; }

public sealed class ResourceList(ManufacturingCatalogService s) : CatalogListEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceSave(ManufacturingCatalogService s) : CatalogSaveEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceExport(ManufacturingCatalogService s) : CatalogExportEndpoint<Resource>(s) { protected override string Catalog => "resources"; }
public sealed class ResourceOptions(ManufacturingCatalogService s) : CatalogListEndpoint<Resource>(s) { protected override string Catalog => "resources"; protected override bool IsOptions => true; }
public sealed class ResourceCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<Resource>(s) { protected override string Catalog => "resources"; protected override bool Create => true; }

public sealed class ResourceGroupList(ManufacturingCatalogService s) : CatalogListEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupSave(ManufacturingCatalogService s) : CatalogSaveEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupExport(ManufacturingCatalogService s) : CatalogExportEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; }
public sealed class ResourceGroupOptions(ManufacturingCatalogService s) : CatalogListEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; protected override bool IsOptions => true; }
public sealed class ResourceGroupCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; protected override bool Create => true; }

public sealed class CapabilityList(ManufacturingCatalogService s) : CatalogListEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilitySave(ManufacturingCatalogService s) : CatalogSaveEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityExport(ManufacturingCatalogService s) : CatalogExportEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; }
public sealed class CapabilityOptions(ManufacturingCatalogService s) : CatalogListEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; protected override bool IsOptions => true; }
public sealed class CapabilityCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; protected override bool Create => true; }

public sealed class OperationMasterList(ManufacturingCatalogService s) : CatalogListEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterSave(ManufacturingCatalogService s) : CatalogSaveEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterExport(ManufacturingCatalogService s) : CatalogExportEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; }
public sealed class OperationMasterOptions(ManufacturingCatalogService s) : CatalogListEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; protected override bool IsOptions => true; }
public sealed class OperationMasterCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; protected override bool Create => true; }

public sealed class ManufacturingCalendarList(ManufacturingCatalogService s) : CatalogListEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarDetail(ManufacturingCatalogService s) : CatalogDetailEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarHydrate(ManufacturingCatalogService s) : CatalogHydrateEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarSave(ManufacturingCatalogService s) : CatalogSaveEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarDeactivate(ManufacturingCatalogService s) : CatalogDeactivateEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarMetadata(ManufacturingCatalogService s) : CatalogMetadataEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarExport(ManufacturingCatalogService s) : CatalogExportEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; }
public sealed class ManufacturingCalendarOptions(ManufacturingCatalogService s) : CatalogListEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; protected override bool IsOptions => true; }
public sealed class ManufacturingCalendarCreate(ManufacturingCatalogService s) : CatalogSaveEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; protected override bool Create => true; }

public sealed class WorkCenterExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<WorkCenter>(s) { protected override string Catalog => "work-centers"; protected override bool Existing => true; }
public sealed class ResourceExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<Resource>(s) { protected override string Catalog => "resources"; protected override bool Existing => true; }
public sealed class ResourceGroupExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<ResourceGroup>(s) { protected override string Catalog => "resource-groups"; protected override bool Existing => true; }
public sealed class CapabilityExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<Capability>(s) { protected override string Catalog => "capabilities"; protected override bool Existing => true; }
public sealed class OperationMasterExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<OperationMaster>(s) { protected override string Catalog => "operation-masters"; protected override bool Existing => true; }
public sealed class ManufacturingCalendarExistingValidate(ManufacturingCatalogService s) : CatalogValidateEndpoint<ManufacturingCalendar>(s) { protected override string Catalog => "manufacturing-calendars"; protected override bool Existing => true; }
