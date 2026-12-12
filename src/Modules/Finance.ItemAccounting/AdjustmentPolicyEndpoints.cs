using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class AdjustmentPolicySearch
{
 public Guid Id{get;set;}public Guid[]? Ids{get;set;}public Guid? AdjustmentTypeId{get;set;}public string? Search{get;set;}public DateOnly? EffectiveDate{get;set;}public Guid? SiteId{get;set;}public bool IncludeInactive{get;set;}public bool IncludeDraft{get;set;}public int Page{get;set;}=1;public int PageSize{get;set;}=25;
}
public sealed record AdjustmentPolicyOption(Guid Id,string Code,string Name,int Revision,long Version,Guid AdjustmentTypeId,long RequiredTypeVersion,bool IsActive,bool IsReleased,bool IsSelectable,string? IneligibilityReason,ReferenceState TypeReference);
public sealed class AdjustmentPolicyRead(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AdjustmentPolicyService service):Endpoint<AdjustmentPolicySearch,object>
{
 public override void Configure(){Get("/api/v1/finance/adjustment-posting-policies","/api/v1/finance/adjustment-posting-policies/options","/api/v1/finance/adjustment-posting-policies/{Id}");}
 public override async Task HandleAsync(AdjustmentPolicySearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var q=Dtos.Scope<AdjustmentPostingPolicy>(store,scope);if(r.Id!=Guid.Empty){var p=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Adjustment posting policy not found.");Api.SetEtag(HttpContext,p.Version);await Send.OkAsync(await service.DtoAsync(scope,p,ct,r.EffectiveDate),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 saved IDs.");if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);
  var options=HttpContext.Request.Path.Value!.EndsWith("/options",StringComparison.Ordinal);if(options && !r.IncludeDraft && r.Ids is not {Length:>0})q=q.Where(x=>x.IsReleased);if(r.AdjustmentTypeId.HasValue)q=q.Where(x=>x.AdjustmentTypeId==r.AdjustmentTypeId);if(r.SiteId.HasValue)q=q.Where(x=>x.SiteId==null || x.SiteId==r.SiteId);if(r.EffectiveDate.HasValue && r.Ids is not {Length:>0})q=q.Where(x=>x.EffectiveFrom<=r.EffectiveDate && (x.EffectiveTo==null || r.EffectiveDate<x.EffectiveTo));if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));
  var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Revision).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);var dtos=new List<AdjustmentPolicyDto>();foreach(var p in rows)dtos.Add(await service.DtoAsync(scope,p,ct,r.EffectiveDate));
  if(options)await Send.OkAsync(Api.Page(dtos.Select(x=>new AdjustmentPolicyOption(x.Id,x.Code,x.Name,x.Revision,x.Version,x.AdjustmentTypeId,x.RequiredTypeVersion,x.IsActive,x.IsReleased,x.Validation.IsReady,x.Validation.Issues.FirstOrDefault()?.Code,x.TypeReference)).ToArray(),r.Page,r.PageSize),ct);else await Send.OkAsync(Api.Page(dtos,r.Page,r.PageSize),ct);
 }
}
public sealed class AdjustmentPolicyWrite(IRequestScope scope,AdjustmentPolicyService service):Endpoint<AdjustmentPolicySave,AdjustmentPolicyDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/adjustment-posting-policies","/api/v1/finance/adjustment-posting-policies/{Id}");Summary(s=>{s.Summary="Maintain finance-owned versioned adjustment-type offset policy";s.Description="Draft definition CRUD; release immutable definitions separately. Tenant/company/audit are authenticated scope. Selected type/account/dimension/currency source versions must be observed locally; no legacy CostAdjustmentType GL fields are mutated.";s.ExampleRequest=new AdjustmentPolicySave{Code="COUNT-GAIN",Name="Count gain offset",AdjustmentTypeId=Guid.Parse("40000000-0000-0000-0000-000000000001"),RequiredTypeVersion=1,EffectiveFrom=new DateOnly(2026,7,1),Mappings=[new RoleMapping(PostingRole.InventoryAdjustmentGain,MappingMode.Override,Guid.Parse("50000000-0000-0000-0000-000000000001"),1)]};});}
 public override async Task HandleAsync(AdjustmentPolicySave r,CancellationToken ct){var p=await service.SaveAsync(scope,r,HttpContext,ct);var create=HttpContext.Request.Method=="POST";Api.SetEtag(HttpContext,p.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/adjustment-posting-policies/{p.Id}";await Send.ResponseAsync(await service.DtoAsync(scope,p,ct),create?201:200,ct);}
}
public sealed class AdjustmentPolicyRelease(IRequestScope scope,AdjustmentPolicyService service):Endpoint<IdRequest,AdjustmentPolicyDto>
{
 public override void Configure(){Post("/api/v1/finance/adjustment-posting-policies/{Id}/release");}
 public override async Task HandleAsync(IdRequest r,CancellationToken ct){var p=await service.ReleaseAsync(scope,r.Id,HttpContext,ct);Api.SetEtag(HttpContext,p.Version);await Send.OkAsync(await service.DtoAsync(scope,p,ct),ct);}
}
public sealed class AdjustmentPolicyImpact(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<ImpactRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/adjustment-posting-policies/{Id}/affected-parts");}
 public override async Task HandleAsync(ImpactRequest r,CancellationToken ct){Api.RequirePermission(scope,"finance.item-accounting.read");var p=await Dtos.Scope<AdjustmentPostingPolicy>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Adjustment posting policy not found.");var rows=await Dtos.Scope<PartProjection>(store,scope).Where(x=>x.IsStocked).OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).Select(x=>new ImpactPart(x.Id,x.Name,x.Version,"PotentiallyAffected: adjustment type/date/site/origin/account currency must be resolved for the specific transaction")).ToListAsync(ct);await Send.OkAsync(new{PolicyId=p.Id,p.Version,p.AdjustmentTypeId,p.SiteId,p.EffectiveFrom,p.EffectiveTo,Parts=Api.Page(rows,r.Page,r.PageSize)},ct);}
}
public sealed class AdjustmentTypeReferenceOptions(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<SearchRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/adjustment-type-references/options","/api/v1/finance/adjustment-type-references/{Id}");}
 public override async Task HandleAsync(SearchRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var q=Dtos.Scope<AdjustmentTypeProjection>(store,scope);if(r.Id!=Guid.Empty)q=q.Where(x=>x.Id==r.Id);else if(r.Ids is {Length:>0}){if(r.Ids.Length>100)throw new ApiException(422,"TooManyIds","At most 100 IDs.");q=q.Where(x=>r.Ids.Contains(x.Id));}else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));
  var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(r.Id==Guid.Empty?Api.PageOffset(r.Page,r.PageSize):0).Take(r.Id==Guid.Empty?Api.PageSize(r.PageSize)+1:1).Select(x=>new{x.Id,x.Code,x.Name,x.Direction,x.Version,x.IsActive,x.RequiresApproval,x.RequiresReason,x.AllowManualAdjustment,x.AllowCycleCount,x.AllowPhysicalInventory,Reference=new ReferenceState("Observed",x.Version,x.ObservedAt),IsSelectable=x.IsActive && (x.AllowsPositive || x.AllowsNegative)}).ToListAsync(ct);
  if(r.Id!=Guid.Empty){if(rows.Count==0)throw new ApiException(404,"NotFound","Adjustment type reference not found.");Api.SetEtag(HttpContext,rows[0].Version);await Send.OkAsync(rows[0],ct);}else await Send.OkAsync(Api.Page(rows,r.Page,r.PageSize),ct);
 }
}
public sealed class TransactionPreviewMetadata(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure(){Get("/api/v1/finance/adjustment-posting-policies/metadata","/api/v1/finance/accounting-resolution/preview/metadata");}
 public override async Task HandleAsync(CancellationToken ct){Api.RequirePermission(scope,"finance.item-accounting.read");await Send.OkAsync(new{AdjustmentPrecedence=new[]{"Authorized transaction offset Override","Released effective adjustment-type policy (site then company)","No generic part adjustment fallback"},AdjustmentRoles=new[]{"InventoryAdjustmentGain (positive Value)","InventoryAdjustmentLoss (negative Value)"},ValueSemantics="Signed total accounting value, not unit price",Origins=new[]{"Manual","CycleCount","PhysicalInventory"},OverridePermission="finance.itemaccounting.transaction-override",RequiredTypeSourceVersion=true,TransferRequires=new[]{"SourceSiteId","SourceWarehouseId","DestinationSiteId","DestinationWarehouseId","Positive Quantity and Value"},Transit="Optional UseTransit resolves a separate released company-default InventoryInTransit profile; never reuse InventoryAsset",OwnerTypeOptions="/api/v1/cost-adjustment-types/options",ProjectedTypeOptions="/api/v1/finance/adjustment-type-references/options",MaximumPageSize=100,NoSideEffects=true,PostingAuthorized=false},ct);}
}
