using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class ItemActivationOperation : SetupEntity
{
    public Guid PartId { get; set; }
    public Guid CorrelationId { get; set; }
    public Guid RequestedBy { get; set; }
    public long RequiredPartVersion { get; set; }
    public string RequiredSetupStatus { get; set; } = "";
    public string ApprovedPermission { get; set; } = "";
    public string ApprovedCapabilitiesJson { get; set; } = "{}";
    public string RequestDigest { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateOnly EffectiveDate { get; set; }
    public decimal Quantity { get; set; }
    public Guid? SiteId { get; set; }
    public DateTimeOffset Deadline { get; set; }
    public string RequiredSourcePinsJson { get; set; } = "[]";
    public string ObservedSourcePinsJson { get; set; } = "[]";
    public string IssuesJson { get; set; } = "[]";
    public long? ResultPartVersion { get; set; }
    public int Attempts { get; set; }
    public Guid? CanceledBy { get; set; }
    public string? CancelReason { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
public sealed class ItemActivationSelectionGuard : SetupEntity { }
public sealed class ItemActivationAttempt : SetupEntity
{
    public Guid OperationId { get; set; }
    public string Status { get; set; } = "";
    public string IssuesJson { get; set; } = "[]";
    public string ObservedSourcePinsJson { get; set; } = "[]";
}
public sealed record ActivationOperationRequest(Guid? OperationId=null,DateOnly? EffectiveDate=null,decimal? Quantity=null,Guid? SiteId=null);
public sealed record ActivationSourcePin(string Kind,Guid Id,long RequiredVersion,string Match="Exact",long ObservedVersion=0,DateTimeOffset? ObservedAt=null);
public sealed record ActivationOperationDto(Guid Id,long Version,Guid PartId,Guid CorrelationId,string Status,Guid RequestedBy,string ApprovedPermission,long RequiredPartVersion,string RequiredSetupStatus,DateOnly EffectiveDate,decimal Quantity,Guid? SiteId,DateTimeOffset Deadline,int Attempts,long? ResultPartVersion,IReadOnlyList<ActivationSourcePin> RequiredSourcePins,IReadOnlyList<ActivationSourcePin> ObservedSourcePins,IReadOnlyList<ValidationIssue> Issues,string RetryMode,Guid? CanceledBy,string? CancelReason);
// Persisted approval is an owner-created authorization grant, never ambient HTTP/background claims.
// HasPermission is deliberately false: only the private operation core may use the grant.
internal sealed record StoredItemsActor(Guid TenantId,Guid CompanyId,Guid UserId):IRequestScope { public bool HasPermission(string permission)=>false; }
public sealed partial class PartSetupService
{
    internal void GuardActivationSelection()
    {
        var guard=store.Query<ItemActivationSelectionGuard>().SingleOrDefault(x=>x.Id==scope.CompanyId&&x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
        if(guard==null){guard=new ItemActivationSelectionGuard();Api.NewEntity(guard,scope);guard.Id=scope.CompanyId;store.Add(guard);}else Api.Changed(guard,scope);
    }
    private IQueryable<ItemActivationOperation> ActivationOperations=>store.Query<ItemActivationOperation>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
    private ItemActivationOperation ActivationOperation(Guid partId,Guid id)=>ActivationOperations.SingleOrDefault(x=>x.PartId==partId&&x.Id==id)??throw new ApiException(404,"OperationNotFound","Activation operation not found in scope.");
    private static bool ActivationTerminal(string status)=>status is "Succeeded" or "Rejected" or "Superseded" or "Canceled" or "TimedOut" or "Failed";
    private static ActivationOperationDto ActivationDto(ItemActivationOperation op)=>new(op.Id,op.Version,op.PartId,op.CorrelationId,op.Status,op.RequestedBy,op.ApprovedPermission,op.RequiredPartVersion,op.RequiredSetupStatus,op.EffectiveDate,op.Quantity,op.SiteId,op.Deadline,op.Attempts,op.ResultPartVersion,JsonSerializer.Deserialize<ActivationSourcePin[]>(op.RequiredSourcePinsJson)??[],JsonSerializer.Deserialize<ActivationSourcePin[]>(op.ObservedSourcePinsJson)??[],JsonSerializer.Deserialize<ValidationIssue[]>(op.IssuesJson)??[],"Explicit permissioned retry; no scheduler is registered",op.CanceledBy,op.CancelReason);
    public ActivationOperationDto GetActivationOperation(Guid partId,Guid id,HttpContext context)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var op=ActivationOperation(partId,id);Api.SetEtag(context,op.Version);return ActivationDto(op);
    }
    public PageResult<ActivationOperationDto> ListActivationOperations(Guid partId,ListRequest request)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");Part(partId);var q=ActivationOperations.Where(x=>x.PartId==partId);if(request.Ids!=null){var ids=ParseIds(request.Ids);q=q.Where(x=>ids.Contains(x.Id));}if(request.Kind!=null)q=q.Where(x=>x.Status==request.Kind);var size=Api.PageSize(request.PageSize);var page=Api.PageNumber(request.Page);var rows=q.OrderBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(ActivationDto).ToList(),page,size,rows.Count>size);
    }
    private List<ActivationSourcePin> CaptureActivationPins(Item part)
    {
        var pins=new List<ActivationSourcePin>{new("Part",part.Id,part.Version)};
        void ReferencePin(Guid id,string kind,bool readiness=false)
        {
            if(pins.Any(x=>x.Kind==kind&&x.Id==id))return;var reference=References.SingleOrDefault(x=>x.Id==id&&x.Kind==kind);pins.Add(new(kind,id,Math.Max(1,reference?.SourceVersion??1),readiness||reference==null||reference.SourceVersion<=0?"Minimum":"Exact",reference?.SourceVersion??0,reference?.ObservedAt));
        }
        ReferencePin(scope.CompanyId,"Company");var company=References.SingleOrDefault(x=>x.Kind=="Company"&&x.Id==scope.CompanyId);if(company?.CurrencyId is {} currency&&currency!=Guid.Empty)ReferencePin(currency,"Currency");
        foreach(var id in new[]{(Guid?)part.BaseUomId,part.PurchaseUomId,part.SalesUomId,part.ProductionUomId}.Where(x=>x.HasValue).Select(x=>x!.Value).Distinct())ReferencePin(id,"Uom");
        var groupId=(Guid?)part.ItemGroupId;var visited=new HashSet<Guid>();while(groupId.HasValue&&visited.Add(groupId.Value)&&visited.Count<=256){var g=Groups.SingleOrDefault(x=>x.Id==groupId);if(g==null)break;pins.Add(new("Group",g.Id,g.Version));groupId=g.ParentItemGroupId;}
        if(part.ProductFamilyId.HasValue){var family=Families.SingleOrDefault(x=>x.Id==part.ProductFamilyId);if(family!=null)pins.Add(new("Family",family.Id,family.Version));}
        ReferencePin(part.Id,"Accounting",true);
        if(Capabilities(part).RequiresInventoryCosting)foreach(var cost in References.Where(x=>x.Kind=="Costing"&&x.PartId==part.Id).OrderBy(x=>x.Id).Take(101))ReferencePin(cost.Id,"Costing",true);
        foreach(var site in Scoped<ItemSite>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.IsActive)){pins.Add(new("PartSite",site.Id,site.Version));ReferencePin(site.SiteId,"Site");if(site.DefaultWarehouseId.HasValue)ReferencePin(site.DefaultWarehouseId.Value,"Warehouse");foreach(var bin in new[]{site.DefaultPutawayBinId,site.DefaultPickBinId}.Where(x=>x.HasValue))ReferencePin(bin!.Value,"Bin");}
        foreach(var warehouse in Scoped<ItemWarehouse>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.IsActive)){pins.Add(new("PartWarehouse",warehouse.Id,warehouse.Version));ReferencePin(warehouse.WarehouseId,"Warehouse");foreach(var bin in new[]{warehouse.DefaultPutawayBinId,warehouse.DefaultPickBinId,warehouse.DefaultReceivingBinId,warehouse.DefaultShippingBinId,warehouse.FixedBinId}.Where(x=>x.HasValue))ReferencePin(bin!.Value,"Bin");}
        foreach(var conversion in References.Where(x=>x.Kind=="Conversion"&&(x.PartId==part.Id||x.PartId==null)&&x.ToUomId==part.BaseUomId&&(x.FromUomId==part.PurchaseUomId||x.FromUomId==part.SalesUomId||x.FromUomId==part.ProductionUomId)).OrderBy(x=>x.Id).Take(101))ReferencePin(conversion.Id,"Conversion");
        foreach(var revision in Revisions(part.Id).Where(x=>x.Status==RevisionStatus.Released&&x.IsDefault).OrderBy(x=>x.Id).Take(101))pins.Add(new("Revision",revision.Id,revision.Version));
        if(Capabilities(part).RequiresManufacturingMethod)foreach(var method in Methods(part.Id).Where(x=>x.HasReleasedSnapshot&&!x.IsRetired&&x.IsDefault).OrderBy(x=>x.Id).Take(101)){pins.Add(new("MethodRelease",method.Id,method.ReleaseSourceVersion));pins.Add(new("MethodRetirement",method.Id,method.RetirementSourceVersion));if(method.ReadinessSourceVersion>0)pins.Add(new("MethodReadiness",method.Id,method.ReadinessSourceVersion,"Minimum"));}
        Error(pins.Count>500,"TooManySourcePins","references","Activation pin budget is 500; reduce setup complexity.");return pins;
    }
    private ActivationSourcePin ObserveActivationPin(ActivationSourcePin pin,Item part)
    {
        long version=0;DateTimeOffset? at=null;
        switch(pin.Kind)
        {
            case "Part":version=part.Version;break;
            case "Group":version=Groups.SingleOrDefault(x=>x.Id==pin.Id)?.Version??0;break;
            case "Family":version=Families.SingleOrDefault(x=>x.Id==pin.Id)?.Version??0;break;
            case "Revision":version=Revisions(part.Id).SingleOrDefault(x=>x.Id==pin.Id)?.Version??0;break;
            case "MethodRelease":version=Methods(part.Id).SingleOrDefault(x=>x.Id==pin.Id)?.ReleaseSourceVersion??0;break;
            case "MethodRetirement":version=Methods(part.Id).SingleOrDefault(x=>x.Id==pin.Id)?.RetirementSourceVersion??0;break;
            case "MethodReadiness":version=Methods(part.Id).SingleOrDefault(x=>x.Id==pin.Id)?.ReadinessSourceVersion??0;break;
            case "PartSite":version=Scoped<ItemSite>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.Id==pin.Id)?.Version??0;break;
            case "PartWarehouse":version=Scoped<ItemWarehouse>().SingleOrDefault(x=>x.CompanyId==scope.CompanyId&&x.ItemId==part.Id&&x.Id==pin.Id)?.Version??0;break;
            default:var reference=References.SingleOrDefault(x=>x.Kind==pin.Kind&&x.Id==pin.Id);version=reference?.SourceVersion??0;at=reference?.ObservedAt;break;
        }
        return pin with{ObservedVersion=version,ObservedAt=at};
    }
    private void ActivationAttempt(ItemActivationOperation op)
    {
        var attempt=new ItemActivationAttempt{OperationId=op.Id,Status=op.Status,IssuesJson=op.IssuesJson,ObservedSourcePinsJson=op.ObservedSourcePinsJson};Api.NewEntity(attempt,scope);store.Add(attempt);op.Attempts++;Api.Changed(op,scope);if(ActivationTerminal(op.Status))op.CompletedAt=DateTimeOffset.UtcNow;
    }
    private async Task AdvanceActivation(ItemActivationOperation op,CancellationToken ct)
    {
        if(ActivationTerminal(op.Status))return;
        var actor=new StoredItemsActor(op.TenantId,op.CompanyId,op.RequestedBy);var owner=new PartSetupService(store,actor);var part=owner.Part(op.PartId);var issues=new List<ValidationIssue>();
        if(op.ApprovedPermission!="Inventory.Items.Activate"||op.RequestedBy==Guid.Empty||op.ApprovedCapabilitiesJson!=JsonSerializer.Serialize(Capabilities(part))) {op.Status="Rejected";issues.Add(new("permission","ApprovalSnapshotInvalid","Persisted owner authorization/capability grant no longer matches this target."));}
        else if(part.Version!=op.RequiredPartVersion||part.SetupStatus.ToString()!=op.RequiredSetupStatus) {op.Status="Superseded";issues.Add(new("partVersion","VersionConflict","Part changed after the captured activation request; request a new operation."));}
        else if(DateTimeOffset.UtcNow>=op.Deadline){op.Status="TimedOut";issues.Add(new("effectiveDate","ActivationDeadlineExpired","Captured activation business-date window expired; request a new operation."));}
        else
        {
            var pins=JsonSerializer.Deserialize<ActivationSourcePin[]>(op.RequiredSourcePinsJson)??[];var observed=pins.Select(x=>owner.ObserveActivationPin(x,part)).ToList();op.ObservedSourcePinsJson=JsonSerializer.Serialize(observed);
            var changed=observed.FirstOrDefault(x=>x.Match=="Exact"&&x.ObservedVersion!=x.RequiredVersion);
            if(changed!=null){op.Status="Superseded";issues.Add(new("sourcePins","SourceVersionChanged",$"Captured {changed.Kind} reference changed; request a new operation."));}
            else
            {
                var validation=owner.Validate(part,op.EffectiveDate,op.Quantity,op.SiteId);issues.AddRange(validation.Issues);
                if(observed.Any(x=>x.ObservedVersion<x.RequiredVersion))issues.Add(new("sourcePins","ReferenceNotReady","Required snapshot source versions have not arrived."));
                if(issues.Any(x=>x.Code!="ReferenceNotReady"))op.Status="Rejected";
                else if(DateOnly.FromDateTime(DateTime.UtcNow)<op.EffectiveDate){op.Status="Pending";issues.Add(new("effectiveDate","ScheduledActivation","Captured activation date has not arrived; explicit retry is required then."));}
                else if(issues.Count>0)op.Status="WaitingForReferences";
                else
                {
                    // Record final full source vector, and guard local reference snapshots against concurrent invalidation.
                    var finalPins=owner.CaptureActivationPins(part).Select(x=>owner.ObserveActivationPin(x,part)).ToList();op.ObservedSourcePinsJson=JsonSerializer.Serialize(finalPins);
                    foreach(var pin in finalPins.Where(x=>x.Kind is not ("Part" or "Group" or "Family" or "PartSite" or "PartWarehouse"))){var reference=owner.References.SingleOrDefault(x=>x.Id==pin.Id&&x.Kind==pin.Kind);if(reference!=null&&reference.CompanyId==op.CompanyId){reference.Version++;reference.ModifiedAt=DateTimeOffset.UtcNow;}}
                    foreach(var method in owner.Methods(part.Id).Where(x=>x.HasReleasedSnapshot)){method.Version++;method.ModifiedAt=DateTimeOffset.UtcNow;}
                    part.SetupStatus=PartSetupStatus.Active;part.HasBeenActivated=true;owner.Change(part);await owner.Publish(part,ct);op.ResultPartVersion=part.Version;op.Status="Succeeded";
                }
            }
        }
        op.IssuesJson=JsonSerializer.Serialize(issues);ActivationAttempt(op);
    }
    public Task<ActivationOperationDto> RequestActivation(Guid partId,ActivationOperationRequest body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items.Activate");GuardActivationSelection();var digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{partId,body}))));
        if(body.OperationId.HasValue)
        {
            Error(body.OperationId==Guid.Empty,"InvalidId","operationId","Operation identity must be nonempty.");var previous=store.Query<ItemActivationOperation>().SingleOrDefault(x=>x.Id==body.OperationId);
            if(previous!=null){if(previous.TenantId!=scope.TenantId||previous.CompanyId!=scope.CompanyId||previous.RequestedBy!=scope.UserId||previous.PartId!=partId)throw new ApiException(404,"OperationNotFound","Operation identity is not available in scope.");if(previous.RequestDigest!=digest)throw new ApiException(409,"IdempotencyConflict","Operation identity already belongs to a different activation request.","operationId");Api.RequireVersion(context,previous.RequiredPartVersion);Api.SetEtag(context,previous.Version);return ActivationDto(previous);}
        }
        var part=Part(partId);Api.RequireVersion(context,part.Version);if(part.SetupStatus is not (PartSetupStatus.Draft or PartSetupStatus.Inactive))throw new ApiException(409,"InvalidTransition","Only Draft/Inactive setup can request activation.","setupStatus");
        var date=body.EffectiveDate??DateOnly.FromDateTime(DateTime.UtcNow);Error(date<DateOnly.FromDateTime(DateTime.UtcNow)||date>DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),"InvalidEffectiveDate","effectiveDate","Choose today or a date within 30 UTC days.");var quantity=body.Quantity??(part.MinimumOrderQuantity is >0?part.MinimumOrderQuantity.Value:1m);Precision(quantity,"quantity",4,100000000000000m);Error(quantity<=0,"PositiveRequired","quantity","Activation probe quantity must be positive.");if(part.SerialTracking!=SerialTrackingLevel.None)Error(decimal.Truncate(quantity)!=quantity,"IntegralRequired","quantity","Serial activation quantity must be integral.");
        if(body.SiteId.HasValue)Error(!Scoped<ItemSite>().Any(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId&&x.SiteId==body.SiteId&&x.IsActive),"IncompatibleReference","siteId","An enabled owned part-site is required for a requested site context.");
        var validation=Validate(part,date,quantity,body.SiteId);var invalid=validation.Issues.FirstOrDefault(x=>x.Code!="ReferenceNotReady");if(invalid!=null)throw new ApiException(422,invalid.Code,invalid.Message,invalid.Field);
        var op=new ItemActivationOperation{PartId=partId,CorrelationId=Guid.CreateVersion7(),RequestedBy=scope.UserId,RequiredPartVersion=part.Version,RequiredSetupStatus=part.SetupStatus.ToString(),ApprovedPermission="Inventory.Items.Activate",ApprovedCapabilitiesJson=JsonSerializer.Serialize(Capabilities(part)),RequestDigest=digest,EffectiveDate=date,Quantity=quantity,SiteId=body.SiteId,Deadline=new DateTimeOffset(date.AddDays(1).ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc)),RequiredSourcePinsJson=JsonSerializer.Serialize(CaptureActivationPins(part))};Api.NewEntity(op,scope);if(body.OperationId.HasValue)op.Id=body.OperationId.Value;store.Add(op);await AdvanceActivation(op,token);await store.SaveChangesAsync(token);Api.SetEtag(context,op.Version);return ActivationDto(op);
    },ct);
    public Task<ActivationOperationDto> RetryActivation(Guid partId,Guid id,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items.Activate");GuardActivationSelection();var op=ActivationOperation(partId,id);if(op.RequestedBy!=scope.UserId&&!scope.HasPermission("Inventory.Items.Activation.Manage"))throw new ApiException(403,"OperationActorMismatch","Only the requester or activation manager can retry this approval snapshot.");Api.RequireVersion(context,op.Version);await AdvanceActivation(op,token);await store.SaveChangesAsync(token);Api.SetEtag(context,op.Version);return ActivationDto(op);
    },ct);
    public Task<ActivationOperationDto> CancelActivation(Guid partId,Guid id,ActionSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items.Activation.Cancel");var op=ActivationOperation(partId,id);if(op.RequestedBy!=scope.UserId&&!scope.HasPermission("Inventory.Items.Activation.Manage"))throw new ApiException(403,"OperationActorMismatch","Only the requester or activation manager can cancel.");Api.RequireVersion(context,op.Version);if(ActivationTerminal(op.Status))throw new ApiException(409,"TerminalOperation","Terminal operation cannot be canceled.");op.CancelReason=Text(body.Reason,"reason",500,true);op.CanceledBy=scope.UserId;op.Status="Canceled";op.IssuesJson=JsonSerializer.Serialize(new[]{new ValidationIssue("operation","Canceled",op.CancelReason)});ActivationAttempt(op);await store.SaveChangesAsync(token);Api.SetEtag(context,op.Version);return ActivationDto(op);
    },ct);
}
