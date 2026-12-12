using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed record AccountDto(Guid Id,long Version,string Code,string Name,Guid AccountTypeId,Guid? AccountGroupId,Guid? CurrencyId,bool IsActive,bool IsPostingAllowed,bool IsControlAccount,ControlAccountType? ControlAccountType,bool RequiresCostCenter,bool RequiresProfitCenter,IReadOnlyList<string> PermittedRoles,bool IsEligible,string? IneligibilityReason);
public sealed record AccountTypeDto(Guid Id,long Version,string Code,string Name,AccountCategory Category,BalanceSide NormalBalance,bool IsActive);
public sealed record AccountGroupDto(Guid Id,long Version,string Code,string Name,Guid? ParentId,bool IsActive);
public sealed class ChartSetupService(IModuleStore<FinanceChartOfAccountsModule> store,IRequestScope scope,IProjectionExecutionContext? execution=null)
{
 public static readonly string[] Roles=["InventoryAsset","CostOfGoodsSold","SalesRevenue","PurchaseAccrual","PurchaseExpense","InventoryAdjustmentGain","InventoryAdjustmentLoss","ScrapExpense","WIP","MaterialAbsorption","LaborAbsorption","OverheadAbsorption","SubcontractExpense","SubcontractAccrual","PurchasePriceVariance","ManufacturingVariance","RevaluationOffset","InventoryInTransit","LandedCostClearing"];
 public IQueryable<Account> Accounts=>store.Query<Account>().Where(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId && !x.IsDeleted);
 public IQueryable<AccountGroup> Groups=>store.Query<AccountGroup>().Where(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId && !x.IsDeleted);
 // Existing type catalog is tenant-global by explicit legacy schema, never read other tenant types.
 public IQueryable<AccountType> Types=>store.Query<AccountType>().Where(x=>x.TenantId==scope.TenantId && !x.IsDeleted);
 public Guid? ProjectionGeneration=>ChartProjectionScope.ReadGeneration(execution,scope.TenantId,scope.CompanyId);
 public IQueryable<ChartCurrencyReference> Currencies=>store.Query<ChartCurrencyReference>().Where(x=>x.TenantId==scope.TenantId && x.CompanyId==Guid.Empty && (!ProjectionGeneration.HasValue || x.GenerationId==ProjectionGeneration));
 public Task<bool> CurrencyReadyAsync(Guid id,CancellationToken ct)=>Currencies.AnyAsync(x=>x.Id==id && x.IsActive,ct);
 public Task<bool> SiteReadyAsync(Guid id,CancellationToken ct)=>store.Query<ChartScopeReference>().AnyAsync(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId && x.Id==id && (!ProjectionGeneration.HasValue || x.GenerationId==ProjectionGeneration) && x.Kind=="Site" && x.IsActive,ct);
 public static string Name(string value){if(string.IsNullOrWhiteSpace(value)||value.Trim().Length>200)throw new ApiException(422,"InvalidName","Name is required and at most 200 characters.");return value.Trim();}
 public void New(BaseEntity e){e.Id=Guid.CreateVersion7();e.TenantId=scope.TenantId;e.Version=1;e.CreatedAt=DateTime.UtcNow;e.CreatedBy=scope.UserId;}
 public void Changed(BaseEntity e){e.Version++;e.ModifiedAt=DateTime.UtcNow;e.ModifiedBy=scope.UserId;}
 public static string[] Allowed(Account a)=>JsonSerializer.Deserialize<string[]>(a.AllowedRolesJson)??[];
 public static AccountDto Dto(Account a,string? role=null,DateOnly? effective=null,bool typeActive=true,bool groupActive=true,bool currencyActive=true,AccountCategory? category=null)
 {
  var allowed=Allowed(a).Where(x=>!category.HasValue || CategoryAllowsRole(x,category.Value)).ToArray();var reason=!a.IsActive?"InactiveAccount":!typeActive?"InactiveAccountType":!groupActive?"InactiveAccountGroup":!currencyActive?"CurrencyReferenceNotReady":!a.IsPostingAllowed?"PostingNotAllowed":effective.HasValue && ((a.OpenedDate.HasValue && effective.Value<DateOnly.FromDateTime(a.OpenedDate.Value))||(a.ClosedDate.HasValue && effective.Value>=DateOnly.FromDateTime(a.ClosedDate.Value)))?"AccountOutsideEffectivity":role is not null && !allowed.Contains(role)?"RoleNotPermitted":null;
  return new(a.Id,a.Version,a.AccountNumber,a.Name,a.AccountTypeId,a.AccountGroupId,a.CurrencyId,a.IsActive,a.IsPostingAllowed,a.IsControlAccount,a.ControlAccountType,a.RequiresCostCenter,a.RequiresProfitCenter,allowed,reason is null,reason);
 }
 public static AccountTypeDto Dto(AccountType x)=>new(x.Id,x.Version,x.Code,x.Name,x.Category,x.NormalBalance,x.IsActive);
 public static AccountGroupDto Dto(AccountGroup x)=>new(x.Id,x.Version,x.Code,x.Name,x.ParentAccountGroupId,x.IsActive);
 public async Task PublishAccountAsync(Account a,CancellationToken ct)
 {
  var accountType=await Types.SingleOrDefaultAsync(x=>x.Id==a.AccountTypeId,ct);var typeActive=accountType?.IsActive==true;var groupActive=!a.AccountGroupId.HasValue || await Groups.AnyAsync(x=>x.Id==a.AccountGroupId && x.IsActive,ct);
  await store.PublishAsync(new AccountReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=a.TenantId,CompanyId=a.CompanyId,Id=a.Id,Version=a.Version,Code=a.AccountNumber,Name=a.Name,AccountTypeId=a.AccountTypeId,AccountGroupId=a.AccountGroupId,CurrencyId=a.CurrencyId,OpenedDate=a.OpenedDate.HasValue?DateOnly.FromDateTime(a.OpenedDate.Value):null,ClosedDate=a.ClosedDate.HasValue?DateOnly.FromDateTime(a.ClosedDate.Value):null,IsActive=a.IsActive && !a.IsDeleted && typeActive && groupActive && (!a.CurrencyId.HasValue || await CurrencyReadyAsync(a.CurrencyId.Value,ct)),IsPostingAllowed=a.IsPostingAllowed,IsControlAccount=a.IsControlAccount,AllowedRoles=Allowed(a).Where(x=>accountType is not null && CategoryAllowsRole(x,accountType.Category)).ToArray(),RequiresCostCenter=a.RequiresCostCenter,RequiresProfitCenter=a.RequiresProfitCenter},ct);
 }
 public static bool CategoryAllowsRole(string role,AccountCategory category)=>role switch
 {
  "InventoryAsset" or "WIP" or "InventoryInTransit"=>category==AccountCategory.Asset,
  "SalesRevenue"=>category==AccountCategory.Revenue,
  "PurchaseAccrual" or "SubcontractAccrual"=>category==AccountCategory.Liability,
  "LandedCostClearing"=>category is AccountCategory.Asset or AccountCategory.Liability,
  "InventoryAdjustmentGain" or "PurchasePriceVariance" or "ManufacturingVariance"=>category is AccountCategory.Expense or AccountCategory.Revenue,
  "RevaluationOffset"=>category is AccountCategory.Expense or AccountCategory.Revenue or AccountCategory.Equity,
  _=>category==AccountCategory.Expense
 };
 public static void ValidateRoles(string[] roles,bool control,ControlAccountType? controlType,AccountCategory category)
 {
  if(roles.Distinct().Count()!=roles.Length || roles.Any(x=>!Roles.Contains(x)))throw new ApiException(422,"InvalidRoles","Unknown or duplicate posting role.");
  if(roles.Any(x=>!CategoryAllowsRole(x,category)))throw new ApiException(422,"AccountTypeNotEligible","One or more explicitly permitted roles are incompatible with the account type category.");
  // Control accounts need deliberate role policy; inventory control is valid for inventory, never blanket rejected.
  if(control && (controlType!=ControlAccountType.Inventory || roles.Any(x=>x is not ("InventoryAsset" or "WIP" or "InventoryInTransit"))))throw new ApiException(422,"ControlAccountNotEligible","Only inventory control accounts support inventory posting roles in this slice.");
  if(!control && controlType.HasValue)throw new ApiException(422,"InvalidControlType","Control type requires control-account flag.");
 }
}
