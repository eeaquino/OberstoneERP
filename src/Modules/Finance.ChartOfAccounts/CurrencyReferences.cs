using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed class ChartCurrencyReference : ProjectionEntity
{
 public string Code{get;set;}="";public string Name{get;set;}="";
 public DateTimeOffset SourceTimestamp{get;set;}public bool SourceIsActive{get;set;}public bool IsDeleted{get;set;}
 public string? TimeZoneId{get;set;}public string? Locale{get;set;}public string? Symbol{get;set;}public int? DecimalPlaces{get;set;}
 public DateTimeOffset ObservedAt{get;set;}
}
public sealed class ChartHandlerReceipt : ProjectionReceiptEntity {public Guid EventId{get;set;}public string Handler{get;set;}="";}
public sealed class ChartCurrencyReferenceHandler(IModuleStore<FinanceChartOfAccountsModule> store, IProjectionExecutionContext? execution = null):IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
 public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind!="Currency")return Task.CompletedTask;
  var generation=ChartProjectionScope.Generation(execution,m.TenantId,m.CompanyId,true);
  return store.WriteAsync(async token=>
  {
   if(m.EventId==Guid.Empty || m.TenantId==Guid.Empty || m.CompanyId!=Guid.Empty || m.Id==Guid.Empty || m.Version<=0)throw new InvalidOperationException("Invalid tenant-global currency snapshot.");
   const string handler=nameof(ChartCurrencyReferenceHandler);
   var receipt=await store.Query<ChartHandlerReceipt>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==m.CompanyId && x.GenerationId==generation && x.EventId==m.EventId && x.Handler==handler,token);
   if(receipt is not null)return false;
   var row=await store.Query<ChartCurrencyReference>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==m.CompanyId && x.GenerationId==generation && x.Id==m.Id,token);
   var changed=row is null || row.Version<m.Version ||
    (row.Version==m.Version && ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Finance.ChartOfAccounts",m));
   if(changed)
   {
    if(row is null){row=new(){Id=m.Id,GenerationId=generation,TenantId=m.TenantId,CompanyId=Guid.Empty,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}
    row.Version=m.Version;row.Code=m.Code;row.Name=m.Name;row.SourceTimestamp=m.Timestamp;row.SourceIsActive=m.IsActive;row.IsDeleted=m.IsDeleted;row.TimeZoneId=m.TimeZoneId;row.Locale=m.Locale;row.Symbol=m.Symbol;row.DecimalPlaces=m.DecimalPlaces;row.IsActive=m.IsActive && !m.IsDeleted;row.ObservedAt=DateTimeOffset.UtcNow;row.ModifiedAt=DateTimeOffset.UtcNow;
   }
   // Projection evidence and its receipt are isolated by epoch. Business invalidation is live-only.
   store.Add(new ChartHandlerReceipt{GenerationId=generation,Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=Guid.Empty,EventId=m.EventId,Handler=handler,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow});
   await store.SaveChangesAsync(token);
   if(changed && execution?.Current?.IsStandby != true)
   {
    var affected=await store.Query<Account>().Where(x=>x.TenantId==m.TenantId && x.CurrencyId==m.Id && !x.IsDeleted).ToListAsync(token);
    foreach(var a in affected)
    {
     a.Version++;a.ModifiedAt=DateTime.UtcNow;
     var accountType=await store.Query<AccountType>().SingleOrDefaultAsync(x=>x.TenantId==a.TenantId && x.Id==a.AccountTypeId && !x.IsDeleted,token);var typeActive=accountType?.IsActive==true;var groupActive=!a.AccountGroupId.HasValue || await store.Query<AccountGroup>().AnyAsync(x=>x.TenantId==a.TenantId && x.CompanyId==a.CompanyId && x.Id==a.AccountGroupId && x.IsActive && !x.IsDeleted,token);
     await store.PublishAsync(new AccountReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=a.TenantId,CompanyId=a.CompanyId,Id=a.Id,Version=a.Version,Code=a.AccountNumber,Name=a.Name,AccountTypeId=a.AccountTypeId,AccountGroupId=a.AccountGroupId,CurrencyId=a.CurrencyId,OpenedDate=a.OpenedDate.HasValue?DateOnly.FromDateTime(a.OpenedDate.Value):null,ClosedDate=a.ClosedDate.HasValue?DateOnly.FromDateTime(a.ClosedDate.Value):null,IsActive=a.IsActive && row!.IsActive && typeActive && groupActive,IsPostingAllowed=a.IsPostingAllowed,IsControlAccount=a.IsControlAccount,AllowedRoles=ChartSetupService.Allowed(a).Where(role=>accountType is not null && ChartSetupService.CategoryAllowsRole(role,accountType.Category)).ToArray(),RequiresCostCenter=a.RequiresCostCenter,RequiresProfitCenter=a.RequiresProfitCenter},token);
    }
   }
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
