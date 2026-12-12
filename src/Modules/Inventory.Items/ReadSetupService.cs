using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed record ReferenceDto(Guid Id,string Kind,string Code,string Name,bool IsActive,ReferenceState State,Guid? ParentId,Guid? SiteId,long? PartSourceVersion = null,bool? IsReady = null,Guid? RevisionId = null,long? RevisionSourceVersion = null);

public sealed partial class PartSetupService
{
    private ReferenceDto Reference(Guid id,string kind)
    {
        var r=References.SingleOrDefault(x=>x.Id==id&&x.Kind==kind);
        return r==null?new(id,kind,"","Unresolved reference",false,new("Unknown",0,null),null,null):new(r.Id,r.Kind,r.Code,r.Name,r.IsActive,new(r.IsActive?"Observed":"Inactive",r.SourceVersion,r.ObservedAt),r.ParentId,r.SiteId,r.PartSourceVersion,r.Kind is "Accounting" or "Costing" or "MethodReadiness"?r.IsReady:null,r.RevisionId,r.RevisionSourceVersion);
    }
    private IReadOnlyList<ReferenceDto> Evidence(Item item)
    {
        var evidence=new List<ReferenceDto>{Reference(scope.CompanyId,"Company"),Reference(item.BaseUomId,"Uom"),Reference(item.Id,"Accounting")};
        foreach(var id in new[]{item.PurchaseUomId,item.SalesUomId,item.ProductionUomId}.Where(x=>x.HasValue).Select(x=>x!.Value).Distinct())evidence.Add(Reference(id,"Uom"));
        var costs=References.Where(x=>x.Kind=="Costing"&&x.PartId==item.Id).OrderBy(x=>x.Id).Take(101).ToList();evidence.AddRange(costs.Take(100).Select(x=>Reference(x.Id,"Costing")));if(costs.Count==0&&Capabilities(item).RequiresInventoryCosting)evidence.Add(Reference(item.Id,"Costing"));var company=References.SingleOrDefault(x=>x.Kind=="Company"&&x.Id==scope.CompanyId);if(company?.CurrencyId is {} currency)evidence.Add(Reference(currency,"Currency"));return evidence;
    }
    public PartDto ValidatePart(Guid id){Api.RequirePermission(scope,"Inventory.Items.Read");return Dto(Part(id));}
    public PageResult<CatalogDto> HydrateCatalog(bool groups,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required for hydration.");return CatalogList(groups,body);}
    public PageResult<RevisionDto> HydrateRevisions(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required for hydration.");return RevisionList(partId,body);}
    public PageResult<OptionDto> CatalogOptions(bool groups,ListRequest body){var page=CatalogList(groups,body);return new(page.Items.Select(x=>new OptionDto(x.Id,x.Code,x.Name,x.Version,x.IsActive,x.IsActive?null:"Inactive.")).ToList(),page.Page,page.PageSize,page.HasMore);}
    public PageResult<OptionDto> RevisionOptions(Guid partId,ListRequest body){var page=RevisionList(partId,body);return new(page.Items.Select(x=>new OptionDto(x.Id,x.RevisionCode,x.Specification??x.RevisionCode,x.Version,x.Status=="Released"&&x.EffectiveFrom.HasValue,x.Status!="Released"?"Revision is not released.":x.EffectiveFrom.HasValue?null:"Revision effectivity has not been established.")).ToList(),page.Page,page.PageSize,page.HasMore);}
    public PageResult<ReferenceDto> ReferenceList(ListRequest body)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var q=References;if(body.Kind!=null)q=q.Where(x=>x.Kind==body.Kind);if(body.PartId.HasValue)q=q.Where(x=>x.PartId==body.PartId||(x.Kind=="Accounting"&&x.Id==body.PartId));if(body.Ids!=null){var ids=ParseIds(body.Ids);q=q.Where(x=>ids.Contains(x.Id));}if(body.Search!=null)q=q.Where(x=>x.Code.Contains(body.Search)||x.Name.Contains(body.Search));var size=Api.PageSize(body.PageSize);var page=Math.Max(1,body.Page);var rows=q.OrderBy(x=>x.Kind).ThenBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(x=>new ReferenceDto(x.Id,x.Kind,x.Code,x.Name,x.IsActive,new(x.IsActive?"Observed":"Inactive",x.SourceVersion,x.ObservedAt),x.ParentId,x.SiteId,x.PartSourceVersion,x.Kind is "Accounting" or "Costing" or "MethodReadiness"?x.IsReady:null,x.RevisionId,x.RevisionSourceVersion)).ToList(),page,size,rows.Count>size);
    }
    public object Metadata()
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");return new{
            publicTerm="Part",identity="Item",version="strong ETag",setupStatuses=Enum.GetNames<PartSetupStatus>(), lifecycleStatuses=Enum.GetNames<ItemLifecycleStatus>(),itemTypes=Enum.GetNames<ItemType>(),productTypes=Enum.GetNames<ItemProductType>(),serialTracking=Enum.GetNames<SerialTrackingLevel>(),lotTracking=Enum.GetNames<LotTrackingLevel>(),revisionControl=Enum.GetNames<RevisionControlMode>(),revisionStatuses=Enum.GetNames<RevisionStatus>(),
            activationMatrix=new[]{new{itemType="Purchased",productType="Stock",available=true},new{itemType="Manufactured",productType="Stock",available=true},new{itemType="Purchased",productType="NonStock",available=true},new{itemType="Purchased",productType="Service",available=true},new{itemType="Service",productType="Service",available=true}},
            capabilityRules=new{nonStock=new{requiresWarehouse=false,requiresStockedSite=false,requiresInventoryCosting=false,requiresManufacturingMethod=false,allowsStockQuantities=false,allowsInventoryTracking=false,finance="Exact classification/company/base-currency source vector and applicable PurchaseExpense/SalesRevenue roles certified by Finance",siteIsStockedDefault=false},stockRevisionRequired="Blocked until revision-aware stock execution capability exists"},
            activationOperations=new{durable=true,create="POST /api/v1/inventory/parts/{id}/activation-operations",poll="GET returned Location",retry="POST returned Location/retry with operation ETag",cancel="POST returned Location/cancel with operation ETag and reason",scheduler="None: Pending/WaitingForReferences advances only on explicit authorized retry",sourcePins="Exact captured part/master/catalog versions; missing/readiness evidence may arrive at the required minimum version",businessDateWindow="UTC effective date from today through 30 days; stored window expires at UTC midnight after that date"}, 
            barcodeTypes=Enum.GetNames<BarcodeType>(), alternativeTypes=Enum.GetNames<AlternativeType>(),pickStrategies=Enum.GetNames<OberstoneERP.Modules.Inventory.Common.Contracts.PickStrategy>(),putawayStrategies=Enum.GetNames<OberstoneERP.Modules.Inventory.Common.Contracts.PutawayStrategy>(),
            setupTransitions=new[]{"Draft/Inactive:Activate:Active","Active:Deactivate:Inactive","Draft/Active/Inactive:Archive:Archived"},
            immutableFields=new[]{"partNumber (reserved identity)","released revision specifications","costingMethod and runtime costs (Costing owner)","legacy GL assignments (ItemAccounting owner)"},
            overrideSemantics=new{quantityNull="Inherit Site",siteLeadTimeNull="Inherit Part",warehouseBooleanFields="Stored explicit IsStocked; purchase/sales/manufacturing inherited from Site"},
            traversalBudgets=new{groupDepth=255,groupImpactNodes=1000},businessDateBasis="UTC company-wide setup activation; explicit captured date/quantity/site on activation operations",projectionFreshness="Observed snapshots, not an authoritative cross-owner lock; local activation guards protect owned reference invalidation",requiredEvidence="Exact Part/Type/Company/BaseCurrency source vector for Finance; Costing required only for stock", 
            requiredFields=new[]{"partNumber","name","itemGroupId","baseUomId"},lengths=new{partNumber=50,name=200,description=1000,searchKeywords=500,revisionCode=50,barcode=100},quantityPrecision=4,weightUnit="kg",volumeUnit="m3",manufacturingActivationQuantity="positive minimumOrderQuantity or 1; operational owners resolve exact order quantity", 
            revisionTransitions=new[]{"Draft:Submit:InReview","InReview:Approve:Approved","InReview:Reject:Rejected","InReview/Approved/Rejected:ReturnToDraft:Draft","Approved:Release:Released","Released:Obsolete:Obsolete"},
            features=new{purchasedStockActivation=true,manufacturingActivation=true,purchasedServiceActivation=true,serviceActivation=true,purchasedNonStockActivation=true,durableActivationOperations=true,futureLifecycleScheduling=false,outputUomConversion=false,revisionRequiredInventory=false,editableCosts=false,editableLegacyGl=false,apiIdempotency="host adapter",cloneManufacturingDefinitions=false},
            lookups=new{uoms="/api/v1/inventory/uoms/options",sites="/api/v1/sites/options",warehouses="/api/v1/inventory/warehouses/options",bins="/api/v1/inventory/bins/options",gl="/api/v1/finance/gl-accounts/options"},
            invalidationHints=new[]{"siteId changes invalidate warehouseId","warehouseId changes invalidate bin IDs","baseUomId changes require inventory-use evidence"}, effectivity="[effectiveFrom,effectiveTo)", archiveMode="preserve identity; no number reuse",permissions=new[]{"Inventory.Items.Read","Inventory.Items.Create","Inventory.Items.Edit","Inventory.Items.Activate","Inventory.Items.Activation.Cancel","Inventory.Items.Activation.Manage","Inventory.Items.Deactivate","Inventory.Items.Archive","Inventory.Items.Lifecycle","Inventory.Items.Clone","Inventory.Items.Groups.Create","Inventory.Items.Groups.Edit","Inventory.Items.Groups.Archive","Inventory.Items.Families.Create","Inventory.Items.Families.Edit","Inventory.Items.Families.Archive","Inventory.Items.Policies.Assign","Inventory.Items.Policies.Edit","Inventory.Items.Barcodes.Create","Inventory.Items.Barcodes.Edit","Inventory.Items.Alternatives.Create","Inventory.Items.Alternatives.Edit","Inventory.Items.Revision.Create","Inventory.Items.Revision.Edit","Inventory.Items.Revision.Delete","Inventory.Items.Revision.Submit","Inventory.Items.Revision.Approve","Inventory.Items.Revision.Reject","Inventory.Items.Revision.Release","Inventory.Items.Revision.Obsolete","Inventory.Items.Revision.ReturnToDraft","Inventory.Items.Revision.Clone"}
        };
    }
}
public sealed class ItemsMetadataEndpoint(PartSetupService service):EndpointWithoutRequest<object>{public override void Configure()=>Get("/api/v1/inventory/parts/metadata");public override Task HandleAsync(CancellationToken ct)=>Send.OkAsync(service.Metadata(),ct);}
public sealed class PartOptionsEndpoint(PartSetupService parts, IRequestScope scope) : Endpoint<ListRequest, PageResult<OptionDto>>
{
    public override void Configure() => Get("/api/v1/inventory/parts/options");

    public override async Task HandleAsync(ListRequest request, CancellationToken ct)
    {
        Api.RequirePermission(scope, "Inventory.Items.Read");
        var page = await Queries.PartPage.LoadAsync(parts, request, request.IncludeInactive, ct);
        var options = page.Items.Select(ToOption).ToList();
        await Send.OkAsync(new PageResult<OptionDto>(options, page.Page, page.PageSize, page.HasMore), ct);
    }

    private static OptionDto ToOption(PartDto part)
    {
        var active = part.SetupStatus == "Active";
        var reason = !active ? "Part is not active." : part.Validation.IsReady ? null : "Readiness evidence is not current.";
        return new(part.Id, part.PartNumber, part.Name, part.Version, active && part.Validation.IsReady, reason);
    }
}
public sealed class ItemsReferencesEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<ReferenceDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/references");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.ReferenceList(request),ct);}
public sealed class PartValidateEndpoint(PartSetupService service):Endpoint<ListRequest,PartDto>{public override void Configure()=>Post("/api/v1/inventory/parts/{id:guid}/validate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.ValidatePart(Route<Guid>("id")),ct);}
