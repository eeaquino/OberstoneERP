using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed record AdjustmentPolicyDto(Guid Id,string Code,string Name,Guid FamilyId,int Revision,long Version,Guid AdjustmentTypeId,long RequiredTypeVersion,Guid? CurrencyId,long RequiredCurrencyVersion,Guid? SiteId,DateOnly EffectiveFrom,DateOnly? EffectiveTo,bool IsActive,bool IsReleased,IReadOnlyList<RoleMapping> Mappings,ReferenceState TypeReference,ValidationResult Validation);
public sealed class AdjustmentPolicySave
{
 public Guid Id{get;set;}public string Code{get;set;}="";public string Name{get;set;}="";public Guid? FamilyId{get;set;}public int Revision{get;set;}=1;public Guid AdjustmentTypeId{get;set;}public long RequiredTypeVersion{get;set;}public Guid? CurrencyId{get;set;}public long RequiredCurrencyVersion{get;set;}public Guid? SiteId{get;set;}public DateOnly EffectiveFrom{get;set;}public DateOnly? EffectiveTo{get;set;}public bool IsActive{get;set;}=true;public RoleMapping[] Mappings{get;set;}=[];
}
public sealed class AdjustmentPolicyService(IModuleStore<FinanceItemAccountingModule> store,AccountingService accounting)
{
 public async Task<AdjustmentPolicyDto> DtoAsync(IRequestScope scope,AdjustmentPostingPolicy policy,CancellationToken ct,DateOnly? businessDate=null)
 {
  var type=await accounting.Scoped<AdjustmentTypeProjection>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==policy.AdjustmentTypeId,ct);
  var issues=new List<ValidationIssue>();if(!policy.IsReleased)issues.Add(new("policy","UnreleasedPolicy","Policy is not released."));if(!policy.IsActive)issues.Add(new("policy","InactivePolicy","Policy is retired."));
  try{await ValidateAsync(scope,policy,policy.IsReleased,ct,businessDate);}catch(ApiException e){issues.Add(new(e.Field??"policy",e.Code,e.Message));}
  return new(policy.Id,policy.Code,policy.Name,policy.FamilyId,policy.Revision,policy.Version,policy.AdjustmentTypeId,policy.RequiredTypeVersion,policy.CurrencyId,policy.RequiredCurrencyVersion,policy.SiteId,policy.EffectiveFrom,policy.EffectiveTo,policy.IsActive,policy.IsReleased,AccountingResolver.Decode<RoleMapping>(policy.MappingsJson),new(type is null?"Unknown":type.Version<policy.RequiredTypeVersion?"Stale":!type.IsActive?"Inactive":"Observed",type?.Version??0,type?.ObservedAt),new(issues.Count==0,issues));
 }
 public async Task ValidateAsync(IRequestScope scope,AdjustmentPostingPolicy policy,bool releasing,CancellationToken ct,DateOnly? businessDate=null)
 {
  if(policy.Revision<=0 || policy.EffectiveFrom==default || policy.EffectiveTo<=policy.EffectiveFrom)throw new ApiException(422,"InvalidPolicyEffectivity","Positive revision and valid half-open interval required.");
  if(businessDate.HasValue && (businessDate<policy.EffectiveFrom || (policy.EffectiveTo.HasValue && businessDate>=policy.EffectiveTo)))throw new ApiException(422,"PolicyOutsideEffectivity","Policy is outside requested business-date effectivity.");
  var type=await accounting.Scoped<AdjustmentTypeProjection>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==policy.AdjustmentTypeId,ct);
  if(type is null || !type.IsActive || policy.RequiredTypeVersion<=0 || type.Version<policy.RequiredTypeVersion || (!type.AllowsPositive && !type.AllowsNegative))throw new ApiException(422,"ReferenceNotReady","Active known-direction adjustment type at selected source version required.");
  if(policy.SiteId.HasValue && !await accounting.Scoped<ScopeProjection>(scope.TenantId,scope.CompanyId).AnyAsync(x=>x.Id==policy.SiteId && x.Kind=="Site" && x.IsActive,ct))throw new ApiException(422,"ReferenceNotReady","Policy site evidence is unknown or inactive.");
  var mappings=AccountingResolver.Decode<RoleMapping>(policy.MappingsJson);
  if(mappings.Any(x=>x.Role is not (PostingRole.InventoryAdjustmentGain or PostingRole.InventoryAdjustmentLoss) || x.Mode!=MappingMode.Override))throw new ApiException(422,"InvalidAdjustmentPolicy","Adjustment policy roles must be explicit gain/loss Override mappings.");
  var required=type.AllowsPositive?PostingRole.InventoryAdjustmentGain:PostingRole.InventoryAdjustmentLoss;
  if(releasing && !mappings.Any(x=>x.Role==required))throw new ApiException(422,"AdjustmentMappingMissing","Released policy needs an explicit mapping for its type's direction.");
  if(policy.CurrencyId.HasValue && (policy.RequiredCurrencyVersion<=0 || !await accounting.Scoped<CurrencyProjection>(scope.TenantId,Guid.Empty).AnyAsync(x=>x.TenantId==scope.TenantId && x.CompanyId==Guid.Empty && x.Id==policy.CurrencyId && x.IsActive && x.Version>=policy.RequiredCurrencyVersion,ct)))throw new ApiException(422,"ReferenceNotReady","Policy currency requires active tenant evidence at selected version.");
  if(!policy.CurrencyId.HasValue && policy.RequiredCurrencyVersion!=0)throw new ApiException(422,"InvalidCurrencyVersion","Currency version requires a selected currency.");
  await accounting.ValidateMappingsAsync(scope,mappings,ct,releasing,businessDate??policy.EffectiveFrom);
  foreach(var m in mappings)
  {
   var account=await accounting.Scoped<AccountProjection>(scope.TenantId,scope.CompanyId).SingleAsync(x=>x.Id==m.AccountId,ct);
   if(account.CurrencyId.HasValue && account.CurrencyId!=policy.CurrencyId)throw new ApiException(422,"PolicyCurrencyRequired","Currency-specific accounts require the matching explicit policy currency.");
   if(businessDate.HasValue && ((account.OpenedDate.HasValue && businessDate<account.OpenedDate) || (account.ClosedDate.HasValue && businessDate>=account.ClosedDate)))throw new ApiException(422,"AccountOutsideEffectivity","Selected account is outside requested business date.");
   if(releasing && ((account.OpenedDate.HasValue && policy.EffectiveFrom<account.OpenedDate) || (account.ClosedDate.HasValue && (policy.EffectiveTo==null || policy.EffectiveTo>account.ClosedDate))))throw new ApiException(422,"AccountOutsideEffectivity","Released policy effectivity must be contained in account effectivity.");
  }
  if(releasing && await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).AnyAsync(x=>x.Id!=policy.Id && x.IsActive && x.IsReleased && x.AdjustmentTypeId==policy.AdjustmentTypeId && x.SiteId==policy.SiteId && (policy.EffectiveTo==null || x.EffectiveFrom<policy.EffectiveTo) && (x.EffectiveTo==null || policy.EffectiveFrom<x.EffectiveTo),ct))throw new ApiException(409,"OverlappingAdjustmentPolicy","Released adjustment policy effectivity overlaps at the same type/site specificity.");
 }
 public async Task PublishAsync(IRequestScope scope,AdjustmentPostingPolicy p,CancellationToken ct)
 {
  await store.PublishAsync(new AdjustmentPostingPolicyChangedV1{TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=p.Id,Version=p.Version,AdjustmentTypeId=p.AdjustmentTypeId,RequiredTypeVersion=p.RequiredTypeVersion,CurrencyId=p.CurrencyId,RequiredCurrencyVersion=p.RequiredCurrencyVersion,FamilyId=p.FamilyId,Revision=p.Revision,SiteId=p.SiteId,EffectiveFrom=p.EffectiveFrom,EffectiveTo=p.EffectiveTo,IsActive=p.IsActive,IsReleased=p.IsReleased},ct);
 }
 public Task<AdjustmentPostingPolicy> SaveAsync(IRequestScope scope,AdjustmentPolicySave r,Microsoft.AspNetCore.Http.HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
 {
  var create=context.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.item-accounting.create":"finance.item-accounting.update");
  var row=create?new AdjustmentPostingPolicy():await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Adjustment posting policy not found.");
  if(create){Api.NewEntity(row,scope);store.Add(row);}else{Api.RequireVersion(context,row.Version);if(row.IsReleased && context.Request.Method!="DELETE")throw new ApiException(409,"ReleasedImmutable","Create another revision; released policy definitions cannot be edited.");Api.Changed(row,scope);}
  if(context.Request.Method=="DELETE")row.IsActive=false;else
  {
   row.Code=Api.NormalizeCode(r.Code);row.Name=Dtos.Name(r.Name);row.FamilyId=r.FamilyId??row.Id;row.Revision=r.Revision;row.AdjustmentTypeId=r.AdjustmentTypeId;row.RequiredTypeVersion=r.RequiredTypeVersion;row.CurrencyId=r.CurrencyId;row.RequiredCurrencyVersion=r.RequiredCurrencyVersion;row.SiteId=r.SiteId;row.EffectiveFrom=r.EffectiveFrom;row.EffectiveTo=r.EffectiveTo;row.IsActive=r.IsActive;row.MappingsJson=JsonSerializer.Serialize(r.Mappings);
   if(r.FamilyId.HasValue && !await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).AnyAsync(x=>x.FamilyId==r.FamilyId,token))throw new ApiException(422,"ReferenceNotReady","Policy family must already exist in this scope.");
   if(await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).AnyAsync(x=>x.Id!=row.Id && ((x.Code==row.Code && x.Revision==row.Revision)||(x.FamilyId==row.FamilyId && x.Revision==row.Revision)),token))throw new ApiException(409,"DuplicatePolicyRevision","Adjustment policy revision exists.");
   await ValidateAsync(scope,row,false,token);
  }
  await PublishAsync(scope,row,token);await store.SaveChangesAsync(token);return row;
 },ct);
 public Task<AdjustmentPostingPolicy> ReleaseAsync(IRequestScope scope,Guid id,Microsoft.AspNetCore.Http.HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
 {
  Api.RequirePermission(scope,"finance.item-accounting.release");var row=await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==id,token)??throw new ApiException(404,"NotFound","Adjustment posting policy not found.");Api.RequireVersion(context,row.Version);
  if(row.IsReleased || !row.IsActive)throw new ApiException(409,"InvalidTransition","Only active draft policies can release.");await ValidateAsync(scope,row,true,token);Api.Changed(row,scope);row.IsReleased=true;await PublishAsync(scope,row,token);await store.SaveChangesAsync(token);return row;
 },ct);
}
