using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class DimensionOptionsRequest
{
 public Guid Id{get;set;}public string Kind{get;set;}="";public DateOnly EffectiveDate{get;set;}public Guid? AccountId{get;set;}public long RequiredAccountVersion{get;set;}public PostingRole? Role{get;set;}public string? Search{get;set;}public Guid[]? Ids{get;set;}public int Page{get;set;}=1;public int PageSize{get;set;}=25;
}
public sealed record DimensionOption(Guid Id,string Kind,string Code,string Name,long Version,bool IsActive,bool IsSelectable,string? IneligibilityReason,DateOnly? EffectiveFrom,DateOnly? EffectiveTo,Guid? ParentId,ReferenceState Reference);
public sealed class AccountingDimensionOptions(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope,AccountingService service):Endpoint<DimensionOptionsRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/accounting-dimensions/options","/api/v1/finance/accounting-dimensions/{Id}");}
 public override async Task HandleAsync(DimensionOptionsRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");if(r.Kind is not ("CostCenter" or "ProfitCenter" or "InternalOrder"))throw new ApiException(422,"InvalidDimensionKind","Kind must be CostCenter, ProfitCenter or InternalOrder.");if(r.EffectiveDate==default)throw new ApiException(422,"BusinessDateRequired","Explicit effective business date required.");if(r.Role.HasValue && !Enum.IsDefined(r.Role.Value))throw new ApiException(422,"InvalidRole","Unknown posting role.");
  if(r.AccountId.HasValue)
  {
   var account=await Dtos.Scope<AccountProjection>(store,scope).SingleOrDefaultAsync(x=>x.Id==r.AccountId,ct);
   if(account is null || account.Version<r.RequiredAccountVersion)throw new ApiException(422,"ReferenceNotReady","Selected account evidence is missing or stale.");
   if(!account.IsActive || !account.IsPostingAllowed || (account.OpenedDate.HasValue && r.EffectiveDate<account.OpenedDate) || (account.ClosedDate.HasValue && r.EffectiveDate>=account.ClosedDate) || (r.Role.HasValue && !AccountingResolver.Decode<string>(account.AllowedRolesJson).Contains(r.Role.Value.ToString())))throw new ApiException(422,"AccountNotEligible","Selected account is not currently role-eligible.");
  }
  var q=Dtos.Scope<DimensionProjection>(store,scope).Where(x=>x.Kind==r.Kind);
  if(r.Id!=Guid.Empty)q=q.Where(x=>x.Id==r.Id);else if(r.Ids is {Length:>0}){if(r.Ids.Length>100)throw new ApiException(422,"TooManyIds","At most 100 IDs.");q=q.Where(x=>r.Ids.Contains(x.Id));}else q=q.Where(x=>x.IsActive && (x.EffectiveFrom==null || x.EffectiveFrom<=r.EffectiveDate) && (x.EffectiveTo==null || r.EffectiveDate<x.EffectiveTo));
  if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));
  var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(r.Id==Guid.Empty?Api.PageOffset(r.Page,r.PageSize):0).Take(r.Id==Guid.Empty?Api.PageSize(r.PageSize)+1:1).ToListAsync(ct);if(r.Id!=Guid.Empty && rows.Count==0)throw new ApiException(404,"NotFound","Dimension reference not found in current scope.");
  var dims=await service.LoadDimensionsAsync(scope.TenantId,scope.CompanyId,rows.Select(x=>x.Id),ct);var context=new ResolutionContext(scope.TenantId,scope.CompanyId,Guid.Empty,null,null,r.EffectiveDate);
  var dtos=rows.Select(x=>{var issue=AccountingResolver.DimensionIssue(context,x.Id,x.Kind,x.Version,dims);return new DimensionOption(x.Id,x.Kind,x.Code,x.Name,x.Version,x.IsActive,issue is null,issue?.Code,x.EffectiveFrom,x.EffectiveTo,x.ParentId,new("Observed",x.Version,x.ObservedAt));}).ToArray();
  if(r.Id!=Guid.Empty){Api.SetEtag(HttpContext,rows[0].Version);await Send.OkAsync(dtos[0],ct);}else await Send.OkAsync(Api.Page(dtos,r.Page,r.PageSize),ct);
 }
}
