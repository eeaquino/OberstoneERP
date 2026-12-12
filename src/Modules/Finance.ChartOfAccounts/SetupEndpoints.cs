using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed class ChartSearch
{
 public Guid Id{get;set;}public Guid[]? Ids{get;set;}public string? Search{get;set;}public string? Role{get;set;}public Guid? AccountTypeId{get;set;}public Guid? AccountGroupId{get;set;}public Guid? CurrencyId{get;set;}public Guid? SiteId{get;set;}public DateOnly? EffectiveDate{get;set;}public int Page{get;set;}=1;public int PageSize{get;set;}=25;public bool IncludeInactive{get;set;}
}
public sealed class AccountRead(ChartSetupService service,IRequestScope scope):Endpoint<ChartSearch,object>
{
 public override void Configure(){Get("/api/v1/finance/gl-accounts","/api/v1/finance/gl-accounts/options","/api/v1/finance/gl-accounts/{Id}");}
 public override async Task HandleAsync(ChartSearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.chart-of-accounts.reference-read");if(r.Role is not null && !ChartSetupService.Roles.Contains(r.Role))throw new ApiException(422,"UnknownPostingRole","Unknown posting role.");
  if(r.SiteId.HasValue && !await service.SiteReadyAsync(r.SiteId.Value,ct))throw new ApiException(422,"ReferenceNotReady","Selected site is unknown, inactive or outside current company.");
  var q=service.Accounts;
  if(r.Id!=Guid.Empty){var a=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Account not found.");Api.SetEtag(HttpContext,a.Version);var accountType=await service.Types.SingleOrDefaultAsync(x=>x.Id==a.AccountTypeId,ct);var typeActive=accountType?.IsActive==true;var groupActive=!a.AccountGroupId.HasValue || await service.Groups.AnyAsync(x=>x.Id==a.AccountGroupId && x.IsActive,ct);await Send.OkAsync(ChartSetupService.Dto(a,r.Role,r.EffectiveDate,typeActive,groupActive,!a.CurrencyId.HasValue || await service.CurrencyReadyAsync(a.CurrencyId.Value,ct),accountType?.Category),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 saved account IDs.");var hydrate=r.Ids is {Length:>0};
  if(hydrate)q=q.Where(x=>r.Ids!.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);
  if(r.AccountTypeId.HasValue)q=q.Where(x=>x.AccountTypeId==r.AccountTypeId);if(r.AccountGroupId.HasValue)q=q.Where(x=>x.AccountGroupId==r.AccountGroupId);if(r.CurrencyId.HasValue)q=q.Where(x=>x.CurrencyId==r.CurrencyId);
  if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.AccountNumber.Contains(r.Search)||x.Name.Contains(r.Search));
  var options=HttpContext.Request.Path.Value!.EndsWith("/options",StringComparison.Ordinal);
  if(options && !hydrate)
  {
   q=q.Where(x=>x.IsPostingAllowed && service.Types.Any(t=>t.Id==x.AccountTypeId && t.IsActive) && (x.AccountGroupId==null || service.Groups.Any(g=>g.Id==x.AccountGroupId && g.IsActive)));
   q=q.Where(x=>x.CurrencyId==null || service.Currencies.Any(c=>c.Id==x.CurrencyId && c.IsActive));
   if(r.Role is not null){var quoted=JsonSerializer.Serialize(r.Role);var categories=Enum.GetValues<AccountCategory>().Where(c=>ChartSetupService.CategoryAllowsRole(r.Role,c)).ToArray();q=q.Where(x=>x.AllowedRolesJson.Contains(quoted) && service.Types.Any(t=>t.Id==x.AccountTypeId && categories.Contains(t.Category)));}
   if(r.EffectiveDate.HasValue){var date=r.EffectiveDate.Value.ToDateTime(TimeOnly.MinValue);q=q.Where(x=>(x.OpenedDate==null || x.OpenedDate<=date)&&(x.ClosedDate==null || date<x.ClosedDate));}
  }
  var rows=await q.OrderBy(x=>x.AccountNumber).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);
  var typeIds=rows.Select(x=>x.AccountTypeId).ToArray();var typeRows=await service.Types.Where(x=>typeIds.Contains(x.Id)).ToListAsync(ct);var activeTypes=typeRows.Where(x=>x.IsActive).Select(x=>x.Id).ToArray();var groupIds=rows.Where(x=>x.AccountGroupId.HasValue).Select(x=>x.AccountGroupId!.Value).ToArray();var activeGroups=await service.Groups.Where(x=>groupIds.Contains(x.Id)&&x.IsActive).Select(x=>x.Id).ToListAsync(ct);
  var currencyIds=rows.Where(x=>x.CurrencyId.HasValue).Select(x=>x.CurrencyId!.Value).ToArray();var activeCurrencies=await service.Currencies.Where(x=>currencyIds.Contains(x.Id) && x.IsActive).Select(x=>x.Id).ToListAsync(ct);
  await Send.OkAsync(Api.Page(rows.Select(x=>ChartSetupService.Dto(x,r.Role,r.EffectiveDate,activeTypes.Contains(x.AccountTypeId),!x.AccountGroupId.HasValue||activeGroups.Contains(x.AccountGroupId.Value),!x.CurrencyId.HasValue||activeCurrencies.Contains(x.CurrencyId.Value),typeRows.SingleOrDefault(t=>t.Id==x.AccountTypeId)?.Category)).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class AccountWriteRequest
{
 public Guid Id{get;set;}public string Code{get;set;}="";public string Name{get;set;}="";public Guid AccountTypeId{get;set;}public Guid? AccountGroupId{get;set;}public Guid? CurrencyId{get;set;}public bool IsActive{get;set;}=true;public bool IsPostingAllowed{get;set;}=true;public bool IsControlAccount{get;set;}public ControlAccountType? ControlAccountType{get;set;}public bool RequiresCostCenter{get;set;}public bool RequiresProfitCenter{get;set;}public string[] PermittedRoles{get;set;}=[];public DateOnly? OpenedDate{get;set;}public DateOnly? ClosedDate{get;set;}
}
public sealed class AccountWrite(IModuleStore<FinanceChartOfAccountsModule> store,ChartSetupService service,IRequestScope scope):Endpoint<AccountWriteRequest,AccountDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/gl-accounts","/api/v1/finance/gl-accounts/{Id}");}
 public override async Task HandleAsync(AccountWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.chart-of-accounts.create":HttpContext.Request.Method=="DELETE"?"finance.chart-of-accounts.archive":"finance.chart-of-accounts.update");var a=await store.WriteAsync(async token=>
  {
   var row=create?new Account{CompanyId=scope.CompanyId}:await service.Accounts.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Account not found.");if(create){service.New(row);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);service.Changed(row);}
   if(HttpContext.Request.Method=="DELETE")row.IsActive=false;else
   {
    var selectedType=await service.Types.SingleOrDefaultAsync(x=>x.Id==r.AccountTypeId && x.IsActive,token)??throw new ApiException(422,"InvalidAccountType","Active account type required.");if(r.AccountGroupId.HasValue && !await service.Groups.AnyAsync(x=>x.Id==r.AccountGroupId && x.IsActive,token))throw new ApiException(422,"InvalidAccountGroup","Active company account group required.");
    if(r.CurrencyId.HasValue && !await service.CurrencyReadyAsync(r.CurrencyId.Value,token))throw new ApiException(422,"CurrencyReferenceNotReady","Selected currency is unknown, inactive or outside tenant scope.");
    ChartSetupService.ValidateRoles(r.PermittedRoles,r.IsControlAccount,r.ControlAccountType,selectedType.Category);
    if(r.ClosedDate.HasValue && r.OpenedDate.HasValue && r.ClosedDate<=r.OpenedDate)throw new ApiException(422,"InvalidEffectivity","Closing date must follow opening date.");
    row.AccountNumber=Api.NormalizeCode(r.Code);row.Name=ChartSetupService.Name(r.Name);row.AccountTypeId=r.AccountTypeId;row.AccountGroupId=r.AccountGroupId;row.CurrencyId=r.CurrencyId;row.IsActive=r.IsActive;row.IsPostingAllowed=r.IsPostingAllowed;row.IsControlAccount=r.IsControlAccount;row.ControlAccountType=r.ControlAccountType;row.RequiresCostCenter=r.RequiresCostCenter;row.RequiresProfitCenter=r.RequiresProfitCenter;row.AllowedRolesJson=JsonSerializer.Serialize(r.PermittedRoles);row.OpenedDate=r.OpenedDate?.ToDateTime(TimeOnly.MinValue);row.ClosedDate=r.ClosedDate?.ToDateTime(TimeOnly.MinValue);
    if(await service.Accounts.AnyAsync(x=>x.Id!=row.Id && x.AccountNumber==row.AccountNumber,token))throw new ApiException(409,"DuplicateCode","Account number already exists.");
   }
   await service.PublishAccountAsync(row,token);await store.SaveChangesAsync(token);return row;
  },ct);Api.SetEtag(HttpContext,a.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/gl-accounts/{a.Id}";await Send.ResponseAsync(ChartSetupService.Dto(a),create?201:200,ct);
 }
}
public sealed class TypeRead(ChartSetupService service,IRequestScope scope):Endpoint<ChartSearch,object>
{
 public override void Configure(){Get("/api/v1/finance/account-types","/api/v1/finance/account-types/options","/api/v1/finance/account-types/{Id}");}
 public override async Task HandleAsync(ChartSearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.chart-of-accounts.reference-read");var q=service.Types;if(r.Id!=Guid.Empty){var t=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Account type not found.");Api.SetEtag(HttpContext,t.Version);await Send.OkAsync(ChartSetupService.Dto(t),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);await Send.OkAsync(Api.Page(rows.Select(ChartSetupService.Dto).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class TypeWriteRequest {public Guid Id{get;set;}public string Code{get;set;}="";public string Name{get;set;}="";public AccountCategory Category{get;set;}public BalanceSide NormalBalance{get;set;}public bool IsActive{get;set;}=true;}
public sealed class TypeWrite(IModuleStore<FinanceChartOfAccountsModule> store,ChartSetupService service,IRequestScope scope):Endpoint<TypeWriteRequest,AccountTypeDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/account-types","/api/v1/finance/account-types/{Id}");}
 public override async Task HandleAsync(TypeWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.chart-of-accounts.create":HttpContext.Request.Method=="DELETE"?"finance.chart-of-accounts.archive":"finance.chart-of-accounts.update");var t=await store.WriteAsync(async token=>
  {
   var row=create?new AccountType():await service.Types.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Account type not found.");if(create){service.New(row);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);service.Changed(row);}
   if(HttpContext.Request.Method=="DELETE")row.IsActive=false;else{row.Code=Api.NormalizeCode(r.Code);row.Name=ChartSetupService.Name(r.Name);row.IsActive=r.IsActive;if(!Enum.IsDefined(r.Category)||!Enum.IsDefined(r.NormalBalance))throw new ApiException(422,"InvalidCategory","Valid category and balance side required.");row.Category=r.Category;row.NormalBalance=r.NormalBalance;if(await service.Types.AnyAsync(x=>x.Id!=row.Id && x.Code==row.Code,token))throw new ApiException(409,"DuplicateCode","Account type code exists.");}
   await store.SaveChangesAsync(token);
   // Tenant-global type changes must refresh account projections in every affected company, not only the caller's company.
   var affected=await store.Query<Account>().Where(x=>x.TenantId==scope.TenantId && x.AccountTypeId==row.Id && !x.IsDeleted).ToListAsync(token);
   foreach(var a in affected){service.Changed(a);await store.PublishAsync(new OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts.AccountReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=a.TenantId,CompanyId=a.CompanyId,Id=a.Id,Version=a.Version,Code=a.AccountNumber,Name=a.Name,AccountTypeId=a.AccountTypeId,AccountGroupId=a.AccountGroupId,CurrencyId=a.CurrencyId,OpenedDate=a.OpenedDate.HasValue?DateOnly.FromDateTime(a.OpenedDate.Value):null,ClosedDate=a.ClosedDate.HasValue?DateOnly.FromDateTime(a.ClosedDate.Value):null,IsActive=a.IsActive && row.IsActive && (!a.AccountGroupId.HasValue || await store.Query<AccountGroup>().AnyAsync(g=>g.TenantId==a.TenantId && g.CompanyId==a.CompanyId && g.Id==a.AccountGroupId && g.IsActive && !g.IsDeleted,token)) && (!a.CurrencyId.HasValue || await store.Query<ChartCurrencyReference>().AnyAsync(c=>c.TenantId==a.TenantId && c.CompanyId==Guid.Empty && (!service.ProjectionGeneration.HasValue || c.GenerationId==service.ProjectionGeneration) && c.Id==a.CurrencyId && c.IsActive,token)),IsPostingAllowed=a.IsPostingAllowed,IsControlAccount=a.IsControlAccount,AllowedRoles=ChartSetupService.Allowed(a).Where(role=>ChartSetupService.CategoryAllowsRole(role,row.Category)).ToArray(),RequiresCostCenter=a.RequiresCostCenter,RequiresProfitCenter=a.RequiresProfitCenter},token);}
   await store.SaveChangesAsync(token);return row;
  },ct);Api.SetEtag(HttpContext,t.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/account-types/{t.Id}";await Send.ResponseAsync(ChartSetupService.Dto(t),create?201:200,ct);
 }
}
public sealed class AccountGroupRead(ChartSetupService service,IRequestScope scope):Endpoint<ChartSearch,object>
{
 public override void Configure(){Get("/api/v1/finance/account-groups","/api/v1/finance/account-groups/options","/api/v1/finance/account-groups/{Id}");}
 public override async Task HandleAsync(ChartSearch r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.chart-of-accounts.reference-read");var q=service.Groups;if(r.Id!=Guid.Empty){var g=await q.SingleOrDefaultAsync(x=>x.Id==r.Id,ct)??throw new ApiException(404,"NotFound","Account group not found.");Api.SetEtag(HttpContext,g.Version);await Send.OkAsync(ChartSetupService.Dto(g),ct);return;}
  if(r.Ids is {Length:>100})throw new ApiException(422,"TooManyIds","At most 100 IDs.");if(r.Ids is {Length:>0})q=q.Where(x=>r.Ids.Contains(x.Id));else if(!r.IncludeInactive)q=q.Where(x=>x.IsActive);if(!string.IsNullOrWhiteSpace(r.Search))q=q.Where(x=>x.Code.Contains(r.Search)||x.Name.Contains(r.Search));var rows=await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(ct);await Send.OkAsync(Api.Page(rows.Select(ChartSetupService.Dto).ToArray(),r.Page,r.PageSize),ct);
 }
}
public sealed class AccountGroupWriteRequest{public Guid Id{get;set;}public string Code{get;set;}="";public string Name{get;set;}="";public Guid? ParentId{get;set;}public bool IsActive{get;set;}=true;}
public sealed class AccountGroupWrite(IModuleStore<FinanceChartOfAccountsModule> store,ChartSetupService service,IRequestScope scope):Endpoint<AccountGroupWriteRequest,AccountGroupDto>
{
 public override void Configure(){Verbs(Http.POST,Http.PUT,Http.DELETE);Routes("/api/v1/finance/account-groups","/api/v1/finance/account-groups/{Id}");}
 public override async Task HandleAsync(AccountGroupWriteRequest r,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";Api.RequirePermission(scope,create?"finance.chart-of-accounts.create":HttpContext.Request.Method=="DELETE"?"finance.chart-of-accounts.archive":"finance.chart-of-accounts.update");var g=await store.WriteAsync(async token=>
  {
   var row=create?new AccountGroup{CompanyId=scope.CompanyId}:await service.Groups.SingleOrDefaultAsync(x=>x.Id==r.Id,token)??throw new ApiException(404,"NotFound","Account group not found.");if(create){service.New(row);store.Add(row);}else{Api.RequireVersion(HttpContext,row.Version);service.Changed(row);}
   if(HttpContext.Request.Method=="DELETE")row.IsActive=false;else
   {
    row.Code=Api.NormalizeCode(r.Code);row.Name=ChartSetupService.Name(r.Name);row.IsActive=r.IsActive;
    if(await service.Groups.AnyAsync(x=>x.Id!=row.Id && x.Code==row.Code,token))throw new ApiException(409,"DuplicateCode","Account group code exists.");
    var seen=new HashSet<Guid>{row.Id};var parent=r.ParentId;var depth=0;while(parent.HasValue){if(!seen.Add(parent.Value))throw new ApiException(422,"GroupCycle","Account group hierarchy would be cyclic.");var p=await service.Groups.SingleOrDefaultAsync(x=>x.Id==parent && x.IsActive,token)??throw new ApiException(422,"InvalidParent","Active company parent group required.");parent=p.ParentAccountGroupId;if(++depth>128)throw new ApiException(422,"HierarchyTooDeep","Maximum hierarchy depth 128.");}row.ParentAccountGroupId=r.ParentId;row.Level=depth;
   }
   await store.SaveChangesAsync(token);var affected=await service.Accounts.Where(x=>x.AccountGroupId==row.Id).ToListAsync(token);foreach(var a in affected){service.Changed(a);await service.PublishAccountAsync(a,token);}await store.SaveChangesAsync(token);return row;
  },ct);Api.SetEtag(HttpContext,g.Version);if(create)HttpContext.Response.Headers.Location=$"/api/v1/finance/account-groups/{g.Id}";await Send.ResponseAsync(ChartSetupService.Dto(g),create?201:200,ct);
 }
}
public sealed class ChartMetadata(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure(){Get("/api/v1/finance/gl-accounts/metadata");}
 public override async Task HandleAsync(CancellationToken ct){Api.RequirePermission(scope,"finance.chart-of-accounts.reference-read");await Send.OkAsync(new{Roles=ChartSetupService.Roles,AccountCategories=Enum.GetNames<AccountCategory>(),BalanceSides=Enum.GetNames<BalanceSide>(),ControlTypes=Enum.GetNames<ControlAccountType>(),MaximumPageSize=100,MaximumHydrationIds=100,TypeScope="Tenant",AccountScope="Company",BalancesExposed=false,RequiredDimensions=new[]{"CostCenter","ProfitCenter"},UnavailableFeatures=new[]{"Site-specific account restrictions beyond company scope","Actual journal posting"}},ct);}
}
