using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed class ChartScopeReference : ProjectionEntity
{
 public string Kind{get;set;}="";public string Code{get;set;}="";public string Name{get;set;}="";
 public DateTimeOffset SourceTimestamp{get;set;}public bool SourceIsActive{get;set;}public bool IsDeleted{get;set;}
 public string? TimeZoneId{get;set;}public Guid? CurrencyId{get;set;}public DateTimeOffset ObservedAt{get;set;}
}
public sealed class ChartScopeReferenceHandler(IModuleStore<FinanceChartOfAccountsModule> store, IProjectionExecutionContext? execution = null):IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)
 {
  var generation=ChartProjectionScope.Generation(execution,m.TenantId,m.CompanyId,true);
  return store.WriteAsync(async token=>
  {
   if(m.EventId==Guid.Empty || m.TenantId==Guid.Empty || m.CompanyId==Guid.Empty || m.Id==Guid.Empty || m.Version<=0 || m.Kind is not ("Company" or "Site") || (m.Kind=="Company" && m.Id!=m.CompanyId))throw new InvalidOperationException("Invalid scope snapshot.");
   const string handler=nameof(ChartScopeReferenceHandler);
   var receipt=await store.Query<ChartHandlerReceipt>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==m.CompanyId && x.GenerationId==generation && x.EventId==m.EventId && x.Handler==handler,token);
   if(receipt is not null)return false;
   var row=await store.Query<ChartScopeReference>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==m.CompanyId && x.GenerationId==generation && x.Id==m.Id,token);
   if(row is not null && row.Kind!=m.Kind)throw new InvalidOperationException("Scope reference crossed kind.");
   if(row is not null && (row.Version>m.Version ||
    (row.Version==m.Version && !ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Finance.ChartOfAccounts",m))))return false;
   if(row is null){row=new(){Id=m.Id,GenerationId=generation,TenantId=m.TenantId,CompanyId=m.CompanyId,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}
   row.Version=m.Version;row.Code=m.Code;row.Name=m.Name;row.SourceTimestamp=m.Timestamp;row.SourceIsActive=m.IsActive;row.IsDeleted=m.IsDeleted;row.TimeZoneId=m.TimeZoneId;row.CurrencyId=m.CurrencyId;row.IsActive=m.IsActive && !m.IsDeleted;row.Kind=m.Kind;row.ObservedAt=DateTimeOffset.UtcNow;row.ModifiedAt=DateTimeOffset.UtcNow;
   store.Add(new ChartHandlerReceipt{GenerationId=generation,Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=m.CompanyId,EventId=m.EventId,Handler=handler,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow});
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
