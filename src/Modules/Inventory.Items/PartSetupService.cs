using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;

public sealed partial class PartSetupService(IModuleStore<InventoryItemsModule> store, IRequestScope scope)
{
    internal IQueryable<T> Scoped<T>() where T : BaseEntity => store.Query<T>().Where(x => x.TenantId == scope.TenantId && !x.IsDeleted);
    internal IQueryable<Item> Parts => Scoped<Item>().Where(x => x.CompanyId == scope.CompanyId);
    internal IQueryable<ItemGroup> Groups => Scoped<ItemGroup>().Where(x => x.CompanyId == scope.CompanyId);
    internal IQueryable<ProductFamily> Families => store.Query<ProductFamily>().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId);
    internal IQueryable<ItemReference> References => store.Query<ItemReference>().Where(x => x.TenantId == scope.TenantId && (x.CompanyId == scope.CompanyId || x.CompanyId == Guid.Empty));
    internal Item Part(Guid id) => Parts.SingleOrDefault(x => x.Id == id) ?? throw new ApiException(404,"PartNotFound","Part not found.");
    internal T New<T>(T value) where T : BaseEntity { if(scope.TenantId==Guid.Empty||scope.CompanyId==Guid.Empty||scope.UserId==Guid.Empty)throw new ApiException(403,"InvalidScope","Authenticated tenant, company and user required."); value.Id = Guid.CreateVersion7(); value.TenantId = scope.TenantId; value.CreatedAt = DateTime.UtcNow; value.CreatedBy = scope.UserId; value.Version = 1; if(value is Item item)item.IsSetupManaged=true; return value; }
    internal void Change(BaseEntity value) { if(value.Version<=0||value.Version==long.MaxValue)throw new ApiException(409,"InvalidVersion","Record version cannot be advanced."); value.Version++; value.ModifiedAt = DateTime.UtcNow; value.ModifiedBy = scope.UserId; }
    internal static T EnumValue<T>(string value, string field) where T : struct, Enum => Enum.TryParse<T>(value, false, out var result) && Enum.IsDefined(result) && result.ToString()==value ? result : throw new ApiException(422,"InvalidEnum","Invalid value.",field);
    private static void Precision(decimal? value,string field,int scale,decimal limit) { if(value.HasValue)Error(decimal.Round(value.Value,scale)!=value || value<=-limit || value>=limit,"InvalidPrecision",field,$"Value supports scale {scale} and must be less than {limit} in magnitude."); }
    private static void Capture(List<ValidationIssue> issues,Action action) { try { action(); } catch(ApiException error) { issues.Add(new(error.Field??"",error.Code,error.Message)); } }
    internal static void Error(bool condition, string code, string field, string message) { if(condition) throw new ApiException(422,code,message,field); }
    internal static string Code(string? value,string field) => Text(value,field,50,true).ToUpperInvariant();
    internal static string Text(string? value, string field, int length, bool required = false) { var result = value?.Trim() ?? ""; Error(result.Length > length || (required && result.Length == 0),"InvalidLength",field,$"Value must {(required ? "be present and " : "")}not exceed {length} characters."); return result; }
    internal void Ref(List<ValidationIssue> issues, Guid id, string kind, string field, Guid? parent = null)
    {
        var reference = References.SingleOrDefault(x => x.Id == id && x.Kind == kind);
        if(reference == null || reference.SourceVersion<=0) issues.Add(new(field,"ReferenceNotReady","Reference has not been observed in this scope."));
        else if(!reference.IsActive) issues.Add(new(field,"InactiveReference","Reference is inactive."));
        else if(parent.HasValue && reference.ParentId != parent && reference.SiteId != parent) issues.Add(new(field,"IncompatibleReference","Reference belongs to another parent."));
    }
    public ValidationResult Validate(Item item,DateOnly? effectiveDate=null,decimal? quantity=null,Guid? siteId=null)
    {
        var issues = new List<ValidationIssue>();
        if(item.LifecycleStatus is ItemLifecycleStatus.OnHold or ItemLifecycleStatus.Discontinued)issues.Add(new("lifecycleStatus","PartNotEligible","Operational lifecycle blocks activation and selection."));
        var today=effectiveDate??DateOnly.FromDateTime(DateTime.UtcNow);var capability=Capabilities(item);
        CapabilityIssues(item,issues,today);
        Ref(issues,scope.CompanyId,"Company","companyId");
        var company=References.SingleOrDefault(x=>x.Kind=="Company"&&x.Id==scope.CompanyId);
        if(company?.CurrencyId is not { } currencyId || currencyId==Guid.Empty)issues.Add(new("currencyId","ReferenceNotReady","Authoritative company currency has not been observed; request bodies cannot supply it."));else Ref(issues,currencyId,"Currency","currencyId");
        var group = Groups.SingleOrDefault(x => x.Id == item.ItemGroupId);
        if(group == null) issues.Add(new("itemGroupId","ReferenceNotReady","Item group has not been observed in this scope."));else if(!group.IsActive)issues.Add(new("itemGroupId","InactiveReference","Item group is inactive."));
        if(item.ProductFamilyId.HasValue){var family=Families.SingleOrDefault(x=>x.Id==item.ProductFamilyId);if(family==null)issues.Add(new("productFamilyId","ReferenceNotReady","Product family has not been observed in this scope."));else if(!family.IsActive)issues.Add(new("productFamilyId","InactiveReference","Product family is inactive."));}
        Ref(issues,item.BaseUomId,"Uom","baseUomId");
        foreach(var selection in new[]{("purchaseUomId",item.PurchaseUomId),("salesUomId",item.SalesUomId),("productionUomId",item.ProductionUomId)})
        {
            if(!selection.Item2.HasValue) continue;
            Ref(issues,selection.Item2.Value,"Uom",selection.Item1);
            if(selection.Item2 != item.BaseUomId)
            {
                var baseUnit=References.SingleOrDefault(x=>x.Kind=="Uom"&&x.Id==item.BaseUomId);var selectedUnit=References.SingleOrDefault(x=>x.Kind=="Uom"&&x.Id==selection.Item2);
                if(baseUnit?.UomClass==null || selectedUnit?.UomClass==null)issues.Add(new(selection.Item1,"ReferenceNotReady","UOM dimensional classes have not been observed."));else if(baseUnit.UomClass!=selectedUnit.UomClass) issues.Add(new(selection.Item1,"IncompatibleUom","UOM dimensional classes must be compatible."));
                var conversions = References.Where(x => x.Kind == "Conversion" && x.IsActive && x.FromUomId == selection.Item2 && x.ToUomId == item.BaseUomId);
                var candidates = (conversions.Any(x=>x.PartId==item.Id)?conversions.Where(x=>x.PartId==item.Id):conversions.Where(x=>x.PartId==null)).Take(2).ToList();
                if(candidates.Count==0)issues.Add(new(selection.Item1,"ReferenceNotReady","A positive direct conversion to base UOM has not been observed."));else if(candidates.Count!=1||candidates[0].Factor is not >0) issues.Add(new(selection.Item1,"IncompatibleUom","Exactly one positive direct conversion to base UOM required."));
            }
        }
        if(capability.RequiresManufacturingMethod)issues.AddRange(ManufacturingIssues(item,null,today,quantity,siteId));
        if(item.IsShelfLifeControlled && item.ShelfLifeDays is not > 0) issues.Add(new("shelfLifeDays","PositiveRequired","Positive shelf life required."));
        var finance = References.SingleOrDefault(x => x.Kind == "Accounting" && x.Id == item.Id);
        var currency=company?.CurrencyId is {} baseCurrency?References.SingleOrDefault(x=>x.Kind=="Currency"&&x.Id==baseCurrency):null;
        if(finance == null || !finance.IsReady || finance.PartSourceVersion != item.Version || finance.PartTypeSourceVersion!=item.Version || finance.Code!=item.ItemType.ToString() || finance.Name!=item.ProductType.ToString() || company==null || finance.CompanySourceVersion!=company.SourceVersion || currency==null || finance.CurrencyId!=currency.Id || finance.CurrencySourceVersion!=currency.SourceVersion || !finance.EffectiveFrom.HasValue || !finance.EffectiveTo.HasValue || finance.EffectiveFrom > today || finance.EffectiveTo <= today) issues.Add(new("accounting","ReferenceNotReady","Finance readiness for this exact part version and business date is required."));
        if(!capability.IsStocked&&finance?.IsReady==true)
        {
            var roles=System.Text.Json.JsonSerializer.Deserialize<string[]>(finance.RequiredRolesJson)??[];
            var required=item.LifecycleStatus==ItemLifecycleStatus.Runout?new[]{"SalesRevenue"}:new[]{"PurchaseExpense","SalesRevenue"};
            if(!required.All(x=>roles.Contains(x,StringComparer.Ordinal)))issues.Add(new("accounting.requiredRoles","ReferenceNotReady","Finance must certify the applicable expense/revenue role set; inventory costing is not a substitute."));
        }
        var costs = References.Where(x=>x.Kind=="Costing" && x.PartId==item.Id && x.IsActive && (!x.EffectiveFrom.HasValue || x.EffectiveFrom<=today) && (!x.EffectiveTo.HasValue || x.EffectiveTo>today)).Take(2).ToList();
        if(capability.RequiresInventoryCosting&&costs.Count>1)issues.Add(new("costing","AmbiguousCostPolicy","Multiple active applicable company-wide inventory cost policies are structurally ambiguous."));
        else if(capability.RequiresInventoryCosting&&(costs.Count!=1 || !costs[0].IsReady || costs[0].PartSourceVersion!=item.Version)) issues.Add(new("costing","ReferenceNotReady","Unambiguous costing readiness for this exact part version and date is required."));
        if(capability.IsStocked&&!Scoped<ItemSite>().Any(x=>x.CompanyId==scope.CompanyId && x.ItemId==item.Id && x.IsActive && x.IsStocked)) issues.Add(new("sites","Required","Stock activation requires an active stocked site."));
        if(capability.RequiresWarehouse&&!Scoped<ItemWarehouse>().Any(x=>x.CompanyId==scope.CompanyId && x.ItemId==item.Id && x.IsActive && x.IsStocked)) issues.Add(new("warehouses","Required","Stock activation requires an active stocked warehouse."));
        foreach(var barcode in Scoped<ItemBarcode>().Where(x=>x.CompanyId==scope.CompanyId && x.ItemId==item.Id && x.IsActive)) { if(barcode.UomId.HasValue)Ref(issues,barcode.UomId.Value,"Uom",$"barcodes[{barcode.Id}].uomId"); if(barcode.Quantity<=0)issues.Add(new($"barcodes[{barcode.Id}].quantity","PositiveRequired","Barcode quantity must be positive.")); }
        foreach(var alternative in Scoped<ItemAlternative>().Where(x=>x.CompanyId==scope.CompanyId && x.ItemId==item.Id && x.IsActive)) { var target=Parts.SingleOrDefault(x=>x.Id==alternative.AlternativeItemId); if(target==null || target.SetupStatus==PartSetupStatus.Archived || target.LifecycleStatus==ItemLifecycleStatus.Discontinued)issues.Add(new($"alternatives[{alternative.Id}].alternativeItemId","ReferenceNotReady","Alternative must be a non-archived, non-discontinued identity in this scope.")); else if(target.BaseUomId!=item.BaseUomId && alternative.ConversionFactor is not >0)issues.Add(new($"alternatives[{alternative.Id}].conversionFactor","IncompatibleUom","Different base UOMs require an explicit positive conversion ratio.")); }
        foreach(var site in Scoped<ItemSite>().Where(x => x.CompanyId == scope.CompanyId && x.ItemId == item.Id && x.IsActive)) issues.AddRange(ValidateSite(site).Issues);
        foreach(var warehouse in Scoped<ItemWarehouse>().Where(x => x.CompanyId == scope.CompanyId && x.ItemId == item.Id && x.IsActive)) issues.AddRange(ValidateWarehouse(warehouse).Issues);
        return new(issues.Count == 0,issues);
    }
    internal PartDto Dto(Item i) => new(i.Id,i.Version,i.ItemNumber,i.Name,i.ItemGroupId,i.ProductFamilyId,i.BaseUomId,i.PurchaseUomId,i.SalesUomId,i.ProductionUomId,i.ItemType.ToString(),i.ProductType.ToString(),i.SetupStatus.ToString(),i.LifecycleStatus.ToString(),i.SerialTracking.ToString(),i.LotTracking.ToString(),i.RevisionControl.ToString(),i.Description,i.SearchKeywords,i.IsShelfLifeControlled,i.ShelfLifeDays,i.MinimumOrderQuantity,i.OrderMultipleQuantity,i.ProcurementLeadTimeDays,Validate(i),Evidence(i),i.NetWeight,i.GrossWeight,i.Volume,i.CommodityCode,i.CountryOfOrigin,i.DangerousGoodsCode,i.LifecycleEffectiveDate.HasValue?DateOnly.FromDateTime(i.LifecycleEffectiveDate.Value):null,i.LifecycleChangeReason,i.LifecycleStatusChangedAt,Capabilities(i));
    internal Task Publish(Item i,CancellationToken ct) => store.PublishAsync(new PartChangedV1 { TenantId=i.TenantId,CompanyId=i.CompanyId,Id=i.Id,Version=i.Version,PartNumber=i.ItemNumber,Name=i.Name,ItemGroupId=i.ItemGroupId,ProductFamilyId=i.ProductFamilyId,ItemType=i.ItemType.ToString(),ProductType=i.ProductType.ToString(),SetupStatus=i.SetupStatus.ToString(),LifecycleStatus=i.LifecycleStatus.ToString(),LifecycleEffectiveDate=i.LifecycleEffectiveDate.HasValue?DateOnly.FromDateTime(i.LifecycleEffectiveDate.Value):null,LifecycleChangeReason=i.LifecycleChangeReason,BaseUomId=i.BaseUomId,PurchaseUomId=i.PurchaseUomId,SalesUomId=i.SalesUomId,ProductionUomId=i.ProductionUomId,RevisionControl=i.RevisionControl.ToString(),SerialTracking=i.SerialTracking.ToString(),LotTracking=i.LotTracking.ToString(),Capabilities=Capabilities(i),IsActive=i.SetupStatus!=PartSetupStatus.Archived && !i.IsDeleted },ct);
    internal void Apply(Item i,PartSave body)
    {
        var code=Code(body.PartNumber,"partNumber"); Error(store.Query<Item>().Any(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId && x.ItemNumber.ToUpper()==code && x.Id!=i.Id),"DuplicatePartNumber","partNumber","Number already reserved.");
        Error(!Groups.Any(x=>x.Id==body.ItemGroupId),"ReferenceNotReady","itemGroupId","An owned group in the current scope is required; external catalog references may remain unresolved in drafts.");
        if(!string.IsNullOrEmpty(i.ItemNumber) && i.ItemNumber.ToUpperInvariant()!=code) throw new ApiException(409,"ImmutablePartNumber","Part numbers remain reserved for historical identity; clone to create a new number.","partNumber");
        // Archived identities also reserve their numbers via the DB unique constraint.
        var serial=EnumValue<SerialTrackingLevel>(body.SerialTracking,"serialTracking"); var lot=EnumValue<LotTrackingLevel>(body.LotTracking,"lotTracking"); var revision=EnumValue<RevisionControlMode>(body.RevisionControl,"revisionControl");
        if(!i.IsSetupManaged || i.HasBeenActivated || i.SetupStatus!=PartSetupStatus.Draft || Methods(i.Id).Any(x=>x.HasReleasedSnapshot))
        {
            if(i.BaseUomId!=body.BaseUomId || i.SerialTracking!=serial || i.LotTracking!=lot || i.RevisionControl!=revision)
                throw new ApiException(409,"UsageEvidenceRequired","Controlled identity/tracking change requires owner inventory-use evidence.","baseUomId");
        }
        var type=EnumValue<ItemType>(body.ItemType,"itemType"); var product=EnumValue<ItemProductType>(body.ProductType,"productType");
        Error(product!=ItemProductType.Stock && (serial!=SerialTrackingLevel.None || lot!=LotTrackingLevel.None),"IncompatibleTracking","productType","Serial and lot tracking require stock classification.");
        Error(product!=ItemProductType.Stock&&body.IsShelfLifeControlled,"StockPolicyNotApplicable","isShelfLifeControlled","Non-stock/service classifications cannot enable inventory shelf-life policy.");
        Error(type==ItemType.Service && product!=ItemProductType.Service,"IncompatibleClassification","productType","Service items must use Service product type.");
        Error(body.ShelfLifeDays<=0,"PositiveRequired","shelfLifeDays","Shelf life must be positive when supplied.");
        if(serial!=SerialTrackingLevel.None) { Error(body.MinimumOrderQuantity.HasValue && decimal.Truncate(body.MinimumOrderQuantity.Value)!=body.MinimumOrderQuantity,"IntegralRequired","minimumOrderQuantity","Serial quantities must be integral."); Error(body.OrderMultipleQuantity.HasValue && decimal.Truncate(body.OrderMultipleQuantity.Value)!=body.OrderMultipleQuantity,"IntegralRequired","orderMultipleQuantity","Serial quantities must be integral."); }
        Error(body.MinimumOrderQuantity < 0,"NonnegativeRequired","minimumOrderQuantity","Quantity cannot be negative."); Error(body.OrderMultipleQuantity <= 0,"PositiveRequired","orderMultipleQuantity","Multiple must be positive."); Error(body.ProcurementLeadTimeDays < 0,"NonnegativeRequired","procurementLeadTimeDays","Lead time cannot be negative.");
        Precision(body.MinimumOrderQuantity,"minimumOrderQuantity",4,100000000000000m);Precision(body.OrderMultipleQuantity,"orderMultipleQuantity",4,100000000000000m);Precision(body.NetWeight,"netWeight",4,100000000m);Precision(body.GrossWeight,"grossWeight",4,100000000m);Precision(body.Volume,"volume",6,1000000m);
        Error(body.NetWeight<0||body.GrossWeight<0,"NonnegativeRequired","netWeight","Weights must be nonnegative.");Error(body.GrossWeight<body.NetWeight,"InvalidWeight","grossWeight","Gross weight cannot be less than net weight.");Error(body.Volume<0,"NonnegativeRequired","volume","Volume must be nonnegative.");var country=Text(body.CountryOfOrigin,"countryOfOrigin",2).ToUpperInvariant();Error(country.Length!=0&&(country.Length!=2||country.Any(x=>x<'A'||x>'Z')),"InvalidCountryCode","countryOfOrigin","Use an ISO two-letter country code.");i.NetWeight=body.NetWeight;i.GrossWeight=body.GrossWeight;i.Volume=body.Volume;i.CommodityCode=Text(body.CommodityCode,"commodityCode",20);i.CountryOfOrigin=country;i.DangerousGoodsCode=Text(body.DangerousGoodsCode,"dangerousGoodsCode",10);
        i.ItemNumber=code; i.Name=Text(body.Name,"name",200,true); i.Description=Text(body.Description,"description",1000); i.SearchKeywords=Text(body.SearchKeywords,"searchKeywords",500); i.ItemGroupId=body.ItemGroupId; i.ProductFamilyId=body.ProductFamilyId; i.BaseUomId=body.BaseUomId; i.PurchaseUomId=body.PurchaseUomId; i.SalesUomId=body.SalesUomId; i.ProductionUomId=body.ProductionUomId; i.ItemType=EnumValue<ItemType>(body.ItemType,"itemType"); i.ProductType=EnumValue<ItemProductType>(body.ProductType,"productType"); i.SerialTracking=serial; i.LotTracking=lot; i.RevisionControl=revision; i.IsShelfLifeControlled=body.IsShelfLifeControlled; i.ShelfLifeDays=body.ShelfLifeDays; i.MinimumOrderQuantity=body.MinimumOrderQuantity; i.OrderMultipleQuantity=body.OrderMultipleQuantity; i.ProcurementLeadTimeDays=body.ProcurementLeadTimeDays;
    }
    public PartDto Get(Guid id,HttpContext context) { Api.RequirePermission(scope,"Inventory.Items.Read"); var part=Part(id); Api.SetEtag(context,part.Version); return Dto(part); }
    public PageResult<PartDto> List(ListRequest request)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read"); var query=Parts; if(!request.IncludeInactive) query=query.Where(x=>x.SetupStatus!=PartSetupStatus.Archived); if(!string.IsNullOrWhiteSpace(request.Search)) { var search=request.Search.Trim().ToLowerInvariant(); query=query.Where(x=>x.ItemNumber.ToLower().Contains(search)||x.Name.ToLower().Contains(search)||(x.SearchKeywords!=null&&x.SearchKeywords.ToLower().Contains(search))); } if(request.Ids!=null) { var ids=ParseIds(request.Ids); query=query.Where(x=>ids.Contains(x.Id)); } var page=Math.Max(1,request.Page); var size=Api.PageSize(request.PageSize); var rows=query.OrderBy(x=>x.ItemNumber).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList(); return new(rows.Take(size).Select(Dto).ToList(),page,size,rows.Count>size);
    }
    internal static Guid[] ParseIds(string input) { var values=input.Split(',',StringSplitOptions.RemoveEmptyEntries); Error(values.Length>100,"TooManyIds","ids","At most 100 IDs."); return values.Select(x=>Guid.TryParse(x,out var id)?id:throw new ApiException(422,"InvalidId","Invalid ID.","ids")).ToArray(); }
    public Task<PartDto> Save(Guid? id,PartSave body,HttpContext context,CancellationToken ct) => store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,id.HasValue?"Inventory.Items.Edit":"Inventory.Items.Create"); var item=id.HasValue?Part(id.Value):New(new Item { CompanyId=scope.CompanyId }); if(id.HasValue) { Api.RequireVersion(context,item.Version); if(item.SetupStatus==PartSetupStatus.Archived) throw new ApiException(409,"Archived","Archived part cannot be edited."); } Apply(item,body); if(id.HasValue) { Change(item); item.SetupStatus=PartSetupStatus.Draft; } else store.Add(item); await store.SaveChangesAsync(token); await Publish(item,token); Api.SetEtag(context,item.Version); return Dto(item);
    },ct);
    public Task<PartDto> Action(Guid id,string action,ActionSave body,HttpContext context,CancellationToken ct) => store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items."+action); if(action=="Activate")GuardActivationSelection(); var item=Part(id); Api.RequireVersion(context,item.Version);
        if(action=="Clone") { var clone=New(new Item{CompanyId=scope.CompanyId}); Apply(clone,new(body.Code??"",item.Name,item.ItemGroupId,item.BaseUomId,item.ProductFamilyId,item.Description,item.SearchKeywords,item.ItemType.ToString(),item.ProductType.ToString(),item.PurchaseUomId,item.SalesUomId,item.ProductionUomId,item.SerialTracking.ToString(),item.LotTracking.ToString(),item.RevisionControl.ToString(),item.IsShelfLifeControlled,item.ShelfLifeDays,item.MinimumOrderQuantity,item.OrderMultipleQuantity,item.ProcurementLeadTimeDays,item.NetWeight,item.GrossWeight,item.Volume,item.CommodityCode,item.CountryOfOrigin,item.DangerousGoodsCode)); store.Add(clone); item=clone; }
        else { if(item.SetupStatus==PartSetupStatus.Archived) throw new ApiException(409,"Archived","Archived part is immutable.");
            switch(action) { case "Activate": if(item.SetupStatus is not (PartSetupStatus.Draft or PartSetupStatus.Inactive)) throw new ApiException(409,"InvalidTransition","Only draft or inactive parts can activate.","setupStatus"); var ready=Validate(item); if(!ready.IsReady) { var issue=ready.Issues[0]; throw new ApiException(422,issue.Code,issue.Message,issue.Field); } item.SetupStatus=PartSetupStatus.Active; item.HasBeenActivated=true; break;
            case "Deactivate": if(item.SetupStatus!=PartSetupStatus.Active) throw new ApiException(409,"InvalidTransition","Only active parts can deactivate.","setupStatus"); Text(body.Reason,"reason",500,true); item.SetupStatus=PartSetupStatus.Inactive; break;
            case "Archive": Text(body.Reason,"reason",500,true); item.SetupStatus=PartSetupStatus.Archived; break;
            case "Lifecycle": Error(body.EffectiveDate.HasValue&&body.EffectiveDate>DateOnly.FromDateTime(DateTime.UtcNow),"FeatureNotAvailable","effectiveDate","Future lifecycle scheduling is not operational in this slice."); var next=EnumValue<ItemLifecycleStatus>(body.LifecycleStatus??"","lifecycleStatus"); if(item.LifecycleStatus==ItemLifecycleStatus.Discontinued && next!=ItemLifecycleStatus.Discontinued) throw new ApiException(409,"InvalidTransition","Discontinued lifecycle is terminal."); item.LifecycleStatus=next; item.LifecycleChangeReason=Text(body.Reason,"reason",500,true); item.LifecycleStatusChangedAt=DateTime.UtcNow; item.LifecycleEffectiveDate=body.EffectiveDate?.ToDateTime(TimeOnly.MinValue); break;
            default: throw new ApiException(404,"UnknownAction","Unknown action."); } Change(item); }
        await store.SaveChangesAsync(token); await Publish(item,token); Api.SetEtag(context,item.Version); return Dto(item);
    },ct);
}
