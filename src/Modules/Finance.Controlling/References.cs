using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;
public sealed class ControllingReference : ProjectionEntity
{
 public string Kind {get;set;}="";
 public bool IsDeleted {get;set;}
 public DateTimeOffset ObservedAt {get;set;}
 public DateTimeOffset SourceTimestamp {get;set;}
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public Guid? CurrencyId {get;set;}
 public string? TimeZoneId {get;set;}
 public string SnapshotJson {get;set;}="";
}
public sealed class ControllingReceipt : ProjectionReceiptEntity {public string Handler{get;set;}="";public Guid EventId{get;set;}}
internal static class ReferenceWriter
{
 public static Task Apply(IModuleStore<FinanceControllingModule> store,Guid eventId,Guid tenant,Guid company,Guid id,long version,string kind,bool active,bool deleted,string handler,CancellationToken ct,IProjectionExecutionContext? execution,IIntegrationEvent actualMessage)
 {
  var generation=ControllingProjectionScope.Generation(execution,tenant,company,true);
  return store.WriteAsync(async token=>
  {
   if(eventId==Guid.Empty||tenant==Guid.Empty||id==Guid.Empty||version<=0 || (kind=="Currency"?company!=Guid.Empty:company==Guid.Empty) || (kind=="Company"&&id!=company))throw new InvalidOperationException("Invalid reference envelope.");
   var receipt=await store.Query<ControllingReceipt>().SingleOrDefaultAsync(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.EventId==eventId&&x.Handler==handler,token);
   if(receipt is not null)return false;
   var row=await store.Query<ControllingReference>().SingleOrDefaultAsync(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id,token);
   if(row is not null&&row.Kind!=kind)throw new InvalidOperationException("Reference identity crossed kind.");
   var changed=row is null||row.Version<version||(row.Version==version&&ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Finance.Controlling",actualMessage));
   if(changed)
   {
    if(row is null){row=new(){Id=id,GenerationId=generation,TenantId=tenant,CompanyId=company,Kind=kind,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}
    row.Version=version;row.IsActive=active;row.IsDeleted=deleted;row.ObservedAt=row.ModifiedAt=DateTimeOffset.UtcNow;
     row.SourceTimestamp=actualMessage.Timestamp;
     row.SnapshotJson=System.Text.Json.JsonSerializer.Serialize(actualMessage,actualMessage.GetType());
     if(actualMessage is ScopeReferenceChangedV1 scopeFact){row.Code=scopeFact.Code;row.Name=scopeFact.Name;row.CurrencyId=scopeFact.CurrencyId;row.TimeZoneId=scopeFact.TimeZoneId;}
     else if(actualMessage is BootstrapReferenceChangedV1 bootstrapFact){row.Code=bootstrapFact.Code;row.Name=bootstrapFact.Name;row.CurrencyId=null;row.TimeZoneId=bootstrapFact.TimeZoneId;}
   }
   store.Add(new ControllingReceipt{GenerationId=generation,Id=Guid.CreateVersion7(),TenantId=tenant,CompanyId=company,Handler=handler,EventId=eventId,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow});
   await store.SaveChangesAsync(token);
   // Upsert/receipt first, then live-only authoritative master invalidation and publication, in one transaction.
   if(changed && execution?.Current?.IsStandby != true)
    await DimensionPublisher.Invalidate(store,tenant,company,id,kind,eventId,token,generation);
   return true;
  },ct);
 }
}
public sealed class ControllingScopeReferenceHandler(IModuleStore<FinanceControllingModule> store,IProjectionExecutionContext? execution=null):IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind is not ("Company" or "Site"))throw new InvalidOperationException("Unsupported scope kind.");
  return ReferenceWriter.Apply(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Kind,m.IsActive,m.IsDeleted,nameof(ControllingScopeReferenceHandler),ct,execution,m);
 }
}
public sealed class ControllingCurrencyReferenceHandler(IModuleStore<FinanceControllingModule> store,IProjectionExecutionContext? execution=null):IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
 public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Currency"?Task.CompletedTask:ReferenceWriter.Apply(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Kind,m.IsActive,m.IsDeleted,nameof(ControllingCurrencyReferenceHandler),ct,execution,m);
}
