using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class SearchRequest { public Guid Id{get;set;} public string? Search{get;set;} public int Page{get;set;}=1; public int PageSize{get;set;}=25; public Guid[]? Ids{get;set;} public bool IncludeInactive{get;set;} }
public sealed record PostingOption(Guid Id,string Code,string Name,long Version,bool IsActive,bool IsSelectable,string? IneligibilityReason);
public sealed record ProfileDto(Guid Id,string Code,string Name,Guid FamilyId,int Revision,long Version,bool IsActive,bool IsReleased,IReadOnlyList<RoleMapping> Mappings);
public sealed record GroupDto(Guid Id,string Code,string Name,long Version,bool IsActive);
public sealed record AssignmentDto(Guid Id,AssignmentTarget TargetKind,Guid TargetId,Guid? SiteId,Guid? ProfileId,long ProfileVersion,Guid? PostingGroupId,DateOnly EffectiveFrom,DateOnly? EffectiveTo,long Version,bool IsActive,IReadOnlyList<RoleMapping> Overrides);
public static class Dtos
{
 public static ProfileDto Profile(PostingProfile p)=>new(p.Id,p.Code,p.Name,p.FamilyId,p.Revision,p.Version,p.IsActive,p.IsReleased,AccountingResolver.Decode<RoleMapping>(p.MappingsJson));
 public static GroupDto Group(PostingGroup p)=>new(p.Id,p.Code,p.Name,p.Version,p.IsActive);
 public static AssignmentDto Assignment(AccountingAssignment p)=>new(p.Id,p.TargetKind,p.TargetId,p.SiteId,p.ProfileId,p.ProfileVersion,p.PostingGroupId,p.EffectiveFrom,p.EffectiveTo,p.Version,p.IsActive,AccountingResolver.Decode<RoleMapping>(p.OverridesJson));
 public static string Name(string value) { if(string.IsNullOrWhiteSpace(value)||value.Trim().Length>200)throw new ApiException(422,"InvalidName","Name is required and at most 200 characters.");return value.Trim(); }
 public static IQueryable<T> Scope<T>(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope)where T:SetupEntity=>store.Query<T>().Where(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId);
}
public sealed class ProfileRead(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<SearchRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/posting-profiles","/api/v1/finance/posting-profiles/options","/api/v1/finance/posting-profiles/{Id}");}
 public override async Task HandleAsync(SearchRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var q=Dtos.Scope<PostingProfile>(store,scope);
  if(r.Id!=Guid.Empty){var row=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Profile not found.");Api.SetEtag(HttpContext,row.Version);await Send.OkAsync(Dtos.Profile(row),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");
  if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);
  if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));
  var options=HttpContext.Request.Path.Value!.EndsWith("/options",StringComparison.Ordinal);if(options && r.Ids is not {Length:>0} && !r.IncludeInactive)q=q.Where(x=>x.IsReleased);
  var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Revision).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);
  if(options)await Send.OkAsync(Api.Page(rows.Select(x=>new PostingOption(x.Id,x.Code,x.Name,x.Version,x.IsActive,x.IsActive && x.IsReleased,!x.IsActive?"InactiveProfile":!x.IsReleased?"UnreleasedProfile":null)).ToArray(),r.Page,r.PageSize),ct);else await Send.OkAsync(Api.Page(rows.Select(Dtos.Profile).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class ProfileWriteRequest {public Guid Id{get;set;} public string Code{get;set;}="";public string Name{get;set;}="";public Guid? FamilyId{get;set;} public int Revision{get;set;}=1;public RoleMapping[] Mappings{get;set;}=[];public bool IsActive{get;set;}=true;}
public sealed class ProfileWrite(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<ProfileWriteRequest,ProfileDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/posting-profiles","/api/v1/finance/posting-profiles/{Id}");}
 public override async Task HandleAsync(ProfileWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.item-accounting.create":"finance.item-accounting.update");
  var p=await store.WriteAsync(async token=>
  {
   var row=create?new PostingProfile():await Dtos.Scope<PostingProfile>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Profile not found.");
   if(create){Api.NewEntity(row,scope);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);if(row.IsReleased && HttpContext.Request.Method!="DELETE")throw new ApiException(409,"ReleasedImmutable","Create another profile revision; released profiles are immutable.");Api.Changed(row,scope);}
   if(HttpContext.Request.Method=="DELETE")row.IsActive=false;
   else
   {
    row.Code=Api.NormalizeCode(r.Code);row.Name=Dtos.Name(r.Name);row.FamilyId=r.FamilyId??row.Id;row.Revision=r.Revision;
    if(r.Revision<=0)throw new ApiException(422,"InvalidRevision","Revision must be positive.");
    if(r.FamilyId.HasValue && !await Dtos.Scope<PostingProfile>(store,scope).AnyAsync(x=>x.FamilyId==r.FamilyId,token))throw new ApiException(422,"ReferenceNotReady","Profile family must already exist in scope.");
    if(await Dtos.Scope<PostingProfile>(store,scope).AnyAsync(x=>x.Id!=row.Id && ((x.Code==row.Code && x.Revision==row.Revision)||(x.FamilyId==row.FamilyId && x.Revision==row.Revision)),token))throw new ApiException(409,"DuplicateProfileRevision","Profile revision already exists.");
    await service.ValidateMappingsAsync(scope,r.Mappings,token);row.MappingsJson=JsonSerializer.Serialize(r.Mappings);row.IsActive=r.IsActive;
   }
   await store.PublishAsync(new PostingProfileChangedV1(Guid.CreateVersion7(),DateTimeOffset.UtcNow,scope.TenantId,scope.CompanyId,row.Id,row.Version,row.IsReleased,row.IsActive),token);await store.SaveChangesAsync(token);await service.InvalidateAsync(scope.TenantId,scope.CompanyId,token);await store.SaveChangesAsync(token);return row;
  },ct);
  Api.SetEtag(HttpContext,p.Version);if(create){HttpContext.Response.StatusCode=201;HttpContext.Response.Headers.Location=$"/api/v1/finance/posting-profiles/{p.Id}";await Send.ResponseAsync(Dtos.Profile(p),201,ct);}else await Send.OkAsync(Dtos.Profile(p),ct);
 }
}
public sealed class IdRequest{public Guid Id{get;set;}}
public sealed class ProfileRelease(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<IdRequest,ProfileDto>
{
 public override void Configure(){Post("/api/v1/finance/posting-profiles/{Id}/release");}
 public override async Task HandleAsync(IdRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.release");var p=await store.WriteAsync(async token=>
  {
   var row=await Dtos.Scope<PostingProfile>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Profile not found.");Api.RequireVersion(HttpContext,row.Version);
   if(row.IsReleased || !row.IsActive)throw new ApiException(409,"InvalidTransition","Profile is released or inactive.");var mappings=AccountingResolver.Decode<RoleMapping>(row.MappingsJson);if(mappings.Length==0)throw new ApiException(422,"EmptyProfile","A released profile needs role mappings.");await service.ValidateMappingsAsync(scope,mappings,token,true);Api.Changed(row,scope);row.IsReleased=true;await store.PublishAsync(new PostingProfileChangedV1(Guid.CreateVersion7(),DateTimeOffset.UtcNow,scope.TenantId,scope.CompanyId,row.Id,row.Version,true,true),token);await store.SaveChangesAsync(token);return row;
  },ct);Api.SetEtag(HttpContext,p.Version);await Send.OkAsync(Dtos.Profile(p),ct);
 }
}
public sealed class GroupRead(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<SearchRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/posting-groups","/api/v1/finance/posting-groups/options","/api/v1/finance/posting-groups/{Id}");}
 public override async Task HandleAsync(SearchRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var q=Dtos.Scope<PostingGroup>(store,scope);if(r.Id!=Guid.Empty){var p=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Posting group not found.");Api.SetEtag(HttpContext,p.Version);await Send.OkAsync(Dtos.Group(p),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);await Send.OkAsync(Api.Page(rows.Select(Dtos.Group).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class GroupWriteRequest {public Guid Id{get;set;}public string Code{get;set;}="";public string Name{get;set;}="";public bool IsActive{get;set;}=true;}
public sealed class GroupWrite(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<GroupWriteRequest,GroupDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/posting-groups","/api/v1/finance/posting-groups/{Id}");}
 public override async Task HandleAsync(GroupWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.item-accounting.create":"finance.item-accounting.update");var p=await store.WriteAsync(async token=>{var row=create?new PostingGroup():await Dtos.Scope<PostingGroup>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Posting group not found.");if(create){Api.NewEntity(row,scope);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);Api.Changed(row,scope);}if(HttpContext.Request.Method=="DELETE")row.IsActive=false;else{row.Code=Api.NormalizeCode(r.Code);row.Name=Dtos.Name(r.Name);row.IsActive=r.IsActive;if(await Dtos.Scope<PostingGroup>(store,scope).AnyAsync(x=>x.Id!=row.Id && x.Code==row.Code,token))throw new ApiException(409,"DuplicateCode","Posting group code exists.");}await store.PublishAsync(new PostingGroupChangedV1(Guid.CreateVersion7(),DateTimeOffset.UtcNow,scope.TenantId,scope.CompanyId,row.Id,row.Version,row.Code,row.Name,row.IsActive),token);await store.SaveChangesAsync(token);await service.InvalidateAsync(scope.TenantId,scope.CompanyId,token);await store.SaveChangesAsync(token);return row;},ct);Api.SetEtag(HttpContext,p.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/posting-groups/{p.Id}";await Send.ResponseAsync(Dtos.Group(p),create?201:200,ct);
 }
}
public sealed class AssignmentSearch {public Guid Id{get;set;} public Guid? TargetId{get;set;}public AssignmentTarget? TargetKind{get;set;}public int Page{get;set;}=1;public int PageSize{get;set;}=25;public Guid[]? Ids{get;set;}public bool IncludeInactive{get;set;}}
public sealed class AssignmentRead(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<AssignmentSearch,object>
{
 public override void Configure(){Get("/api/v1/finance/accounting-assignments","/api/v1/finance/accounting-assignments/options","/api/v1/finance/accounting-assignments/{Id}");}
 public override async Task HandleAsync(AssignmentSearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var q=Dtos.Scope<AccountingAssignment>(store,scope);if(r.Id!=Guid.Empty){var p=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Assignment not found.");Api.SetEtag(HttpContext,p.Version);await Send.OkAsync(Dtos.Assignment(p),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(r.TargetId.HasValue)q=q.Where(x=>x.TargetId==r.TargetId);if(r.TargetKind.HasValue)q=q.Where(x=>x.TargetKind==r.TargetKind);var rows=await q.OrderBy(x=>x.TargetKind).ThenBy(x=>x.TargetId).ThenBy(x=>x.EffectiveFrom).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);await Send.OkAsync(Api.Page(rows.Select(Dtos.Assignment).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class AssignmentWriteRequest
{
 public Guid Id{get;set;}public AssignmentTarget TargetKind{get;set;}public Guid TargetId{get;set;}public Guid? SiteId{get;set;}public Guid? ProfileId{get;set;}public long ProfileVersion{get;set;}public Guid? PostingGroupId{get;set;}public DateOnly EffectiveFrom{get;set;}public DateOnly? EffectiveTo{get;set;}public RoleMapping[] Overrides{get;set;}=[];public bool IsActive{get;set;}=true;
}
public sealed class AssignmentWrite(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<AssignmentWriteRequest,AssignmentDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/accounting-assignments","/api/v1/finance/accounting-assignments/{Id}");}
 public override async Task HandleAsync(AssignmentWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.item-accounting.create":"finance.item-accounting.update");var p=await store.WriteAsync(async token=>
  {
   var row=create?new AccountingAssignment():await Dtos.Scope<AccountingAssignment>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Assignment not found.");if(create){Api.NewEntity(row,scope);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);Api.Changed(row,scope);}
   if(!create)await service.GuardAssignmentScopeAsync(scope,row.TargetKind,row.TargetId,row.SiteId,token);
   if(HttpContext.Request.Method=="DELETE")row.IsActive=false;else
   {
    if(create || row.TargetKind!=r.TargetKind || row.TargetId!=r.TargetId || row.SiteId!=r.SiteId)await service.GuardAssignmentScopeAsync(scope,r.TargetKind,r.TargetId,r.SiteId,token);
    if(!Enum.IsDefined(r.TargetKind)||r.TargetId==Guid.Empty || r.EffectiveFrom==default || (r.EffectiveTo.HasValue && r.EffectiveTo<=r.EffectiveFrom))throw new ApiException(422,"InvalidAssignment","Target and valid half-open dates required.");
    var targetReady=r.TargetKind switch
    {
     AssignmentTarget.Part=>await Dtos.Scope<PartProjection>(store,scope).AnyAsync(x=>x.Id==r.TargetId && x.IsActive,token),
     AssignmentTarget.ItemGroup=>await Dtos.Scope<GroupProjection>(store,scope).AnyAsync(x=>x.Id==r.TargetId && x.IsActive,token),
     AssignmentTarget.PostingGroup=>await Dtos.Scope<PostingGroup>(store,scope).AnyAsync(x=>x.Id==r.TargetId && x.IsActive,token),
     AssignmentTarget.Company=>r.TargetId==scope.CompanyId && await Dtos.Scope<ScopeProjection>(store,scope).AnyAsync(x=>x.Id==r.TargetId && x.Kind=="Company" && x.IsActive,token),
     _=>await Dtos.Scope<ScopeProjection>(store,scope).AnyAsync(x=>x.Id==r.TargetId && x.Kind==(r.TargetKind==AssignmentTarget.Warehouse?"Warehouse":"ProductFamily") && x.IsActive,token)
    };
    if(!targetReady)throw new ApiException(422,"ReferenceNotReady","Assignment target is unknown or inactive.");
    if(r.SiteId.HasValue && !await Dtos.Scope<ScopeProjection>(store,scope).AnyAsync(x=>x.Id==r.SiteId && x.Kind=="Site" && x.IsActive,token))throw new ApiException(422,"ReferenceNotReady","Site is unknown or inactive.");
    if(r.TargetKind==AssignmentTarget.Warehouse && !await Dtos.Scope<ScopeProjection>(store,scope).AnyAsync(x=>x.Id==r.TargetId && (!r.SiteId.HasValue || x.ParentId==r.SiteId),token))throw new ApiException(422,"CrossScopeReference","Warehouse does not belong to selected site.");
    if(r.TargetKind==AssignmentTarget.Warehouse && r.Overrides.Any(x=>x.Role!=PostingRole.InventoryAsset && x.Mode!=MappingMode.Inherit))throw new ApiException(422,"InvalidWarehouseRole","Warehouse overrides only InventoryAsset.");
    if(r.PostingGroupId.HasValue && (r.TargetKind!=AssignmentTarget.Part || !await Dtos.Scope<PostingGroup>(store,scope).AnyAsync(x=>x.Id==r.PostingGroupId && x.IsActive,token)))throw new ApiException(422,"InvalidPostingGroup","Posting groups may only be assigned to parts and must exist.");
    if(r.ProfileId.HasValue && !await Dtos.Scope<PostingProfile>(store,scope).AnyAsync(x=>x.Id==r.ProfileId && x.IsActive && x.IsReleased && x.Version==r.ProfileVersion,token))throw new ApiException(422,"ReferenceNotReady","Exact released profile version required.");
    if(!r.ProfileId.HasValue && r.ProfileVersion!=0)throw new ApiException(422,"InvalidProfileVersion","Profile version requires a profile.");
    await service.ValidateMappingsAsync(scope,r.Overrides,token,false,r.EffectiveFrom);
    if(r.IsActive && await Dtos.Scope<AccountingAssignment>(store,scope).AnyAsync(x=>x.Id!=row.Id && x.IsActive && x.TargetKind==r.TargetKind && x.TargetId==r.TargetId && x.SiteId==r.SiteId && (!r.EffectiveTo.HasValue || x.EffectiveFrom<r.EffectiveTo) && (!x.EffectiveTo.HasValue || r.EffectiveFrom<x.EffectiveTo),token))throw new ApiException(409,"OverlappingAssignment","Equally specific assignment effectivity overlaps.");
    row.TargetKind=r.TargetKind;row.TargetId=r.TargetId;row.SiteId=r.SiteId;row.ProfileId=r.ProfileId;row.ProfileVersion=r.ProfileVersion;row.PostingGroupId=r.PostingGroupId;row.EffectiveFrom=r.EffectiveFrom;row.EffectiveTo=r.EffectiveTo;row.OverridesJson=JsonSerializer.Serialize(r.Overrides);row.IsActive=r.IsActive;
   }
   await store.PublishAsync(new AccountingAssignmentChangedV1(Guid.CreateVersion7(),DateTimeOffset.UtcNow,scope.TenantId,scope.CompanyId,row.Id,row.Version,row.TargetKind.ToString(),row.TargetId,row.IsActive),token);await store.SaveChangesAsync(token);await service.InvalidateAsync(scope.TenantId,scope.CompanyId,token);await store.SaveChangesAsync(token);return row;
  },ct);Api.SetEtag(HttpContext,p.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/accounting-assignments/{p.Id}";await Send.ResponseAsync(Dtos.Assignment(p),create?201:200,ct);
 }
}
public sealed class ResolutionRequest
{
 public Guid PartId{get;set;}public Guid? SiteId{get;set;}public Guid? WarehouseId{get;set;}public DateOnly EffectiveDate{get;set;}public RoleMapping[] DraftOverrides{get;set;}=[];public string? TransactionKind{get;set;}public decimal Quantity{get;set;}=1;public decimal Value{get;set;}public Guid? AdjustmentTypeId{get;set;}
 public long RequiredAdjustmentTypeVersion{get;set;}public RoleMapping? TransactionOverride{get;set;}public string AdjustmentOrigin{get;set;}="Manual";public string? AdjustmentReason{get;set;}public Guid? CurrencyId{get;set;}
 public Guid? SourceSiteId{get;set;}public Guid? SourceWarehouseId{get;set;}public Guid? DestinationSiteId{get;set;}public Guid? DestinationWarehouseId{get;set;}public bool UseTransit{get;set;}
}
public sealed class ResolutionRead(IRequestScope scope,AccountingService service):Endpoint<ResolutionRequest,AccountingResolution>
{
 public override void Configure(){Get("/api/v1/finance/accounting-resolution","/api/v1/finance/parts/{PartId}/accounting-readiness");}
 public override async Task HandleAsync(ResolutionRequest r,CancellationToken ct){Api.RequirePermission(scope,"finance.item-accounting.read");if(r.EffectiveDate==default)throw new ApiException(422,"BusinessDateRequired","Explicit business date is required.");await Send.OkAsync(await service.ResolveAsync(new(scope.TenantId,scope.CompanyId,r.PartId,r.SiteId,r.WarehouseId,r.EffectiveDate),null,ct),ct);}
}
public sealed record PreviewLine(string Side,PostingRole Role,Guid? AccountId,decimal Amount,string? Stage=null,Guid? SiteId=null,Guid? WarehouseId=null,IReadOnlyList<SourceTrace>? Trace=null,ReferenceState? Reference=null,bool IsEligible=false);
public sealed record PreviewResult(AccountingResolution Resolution,IReadOnlyList<PreviewLine> Lines,IReadOnlyList<ValidationIssue> Issues);
public sealed class ResolutionPreview(IRequestScope scope,TransactionPreviewService service):Endpoint<ResolutionRequest,TransactionPreviewResult>
{
 public override void Configure(){Post("/api/v1/finance/accounting-resolution/preview");Summary(s=>{s.Summary="Preview role-aware adjustment or independent warehouse transfer accounting without side effects";s.Description="Adjustment uses authorized transaction offset first, then released type policy, never generic part offset fallback. Transfer independently resolves source/destination InventoryAsset, optionally a released company InventoryInTransit profile. Replace example IDs/source versions with owner lookup results. IsReady describes account setup evidence; it does not approve or authorize journal posting.";s.ExampleRequest=new ResolutionRequest{TransactionKind="Transfer",PartId=Guid.Parse("10000000-0000-0000-0000-000000000001"),EffectiveDate=new DateOnly(2026,7,1),SourceSiteId=Guid.Parse("20000000-0000-0000-0000-000000000001"),SourceWarehouseId=Guid.Parse("30000000-0000-0000-0000-000000000001"),DestinationSiteId=Guid.Parse("20000000-0000-0000-0000-000000000002"),DestinationWarehouseId=Guid.Parse("30000000-0000-0000-0000-000000000002"),Quantity=3,Value=120,UseTransit=true};});}
 public override async Task HandleAsync(ResolutionRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");await Send.OkAsync(await service.PreviewAsync(scope,r,ct),ct);
 }
}
public sealed class CaptureResolution(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<ResolutionRequest,object>
{
 public override void Configure(){Post("/api/v1/finance/parts/{PartId}/accounting-readiness/validate");}
 public override async Task HandleAsync(ResolutionRequest r,CancellationToken ct){Api.RequirePermission(scope,"finance.item-accounting.validate");if(r.EffectiveDate==default)throw new ApiException(422,"BusinessDateRequired","Explicit business date required.");var s=await store.WriteAsync(token=>service.CaptureAsync(scope,new(scope.TenantId,scope.CompanyId,r.PartId,r.SiteId,r.WarehouseId,r.EffectiveDate),token),ct);Api.SetEtag(HttpContext,s.Version);await Send.OkAsync(new{s.Id,s.Version,s.IsReady,s.PartSourceVersion,s.EffectiveDate,s.SiteId,s.WarehouseId,Result=JsonSerializer.Deserialize<AccountingResolution>(s.ResultJson)},ct);}
}
public sealed class RolesEndpoint(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure(){Get("/api/v1/finance/posting-roles");}
 public override async Task HandleAsync(CancellationToken ct){Api.RequirePermission(scope,"finance.item-accounting.read");await Send.OkAsync(new{Roles=Enum.GetNames<PostingRole>(),Modes=Enum.GetNames<MappingMode>(),Targets=Enum.GetNames<AssignmentTarget>(),Effectivity="[from,to)",Precedence=new[]{"InventoryAsset warehouse","Part site","Part company","Part posting group","Nearest item-group site/company","Product family","Company"},RequiredRolePolicy=new{Stock=new[]{"InventoryAsset","CostOfGoodsSold","PurchaseAccrual when purchasable","SalesRevenue when sellable"},NonStockOrService=new[]{"PurchaseExpense when purchasable","SalesRevenue when sellable"},Manufactured=new[]{"WIP","MaterialAbsorption","LaborAbsorption","OverheadAbsorption"},StandardVariance="Only Stock: PurchasePriceVariance when purchasable; ManufacturingVariance when manufactured",NonStockPrerequisites="Exact part/type + active company/base currency snapshots; no inventory/costing/manufacturing prerequisite"},DimensionLookup=new{ProjectedOptions="/api/v1/finance/accounting-dimensions/options",AuthoritativeOwner="Finance.Controlling",SelectedSourceVersionsRequired=true},TransactionPreview=new{AdjustmentPolicies="/api/v1/finance/adjustment-posting-policies",Metadata="/api/v1/finance/accounting-resolution/preview/metadata",Transfer="Independent source/destination warehouse resolution; optional released company transit profile"},UnavailableFeatures=new[]{"Landed-cost posting engine","Actual journal posting"}},ct);}
}
