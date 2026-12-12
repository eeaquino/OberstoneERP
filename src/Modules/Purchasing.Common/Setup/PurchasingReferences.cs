using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
internal static class PurchasingReferenceProjection
{
 public static Task Apply(IModuleStore<PurchasingCommonModule> store,Guid eventId,Guid tenant,Guid company,Guid id,long version,string kind,string code,string name,bool active,bool deleted,DateTimeOffset timestamp,CancellationToken ct,IProjectionExecutionContext? context,IIntegrationEvent actualMessage)
 {
  if(eventId==Guid.Empty||tenant==Guid.Empty||id==Guid.Empty||version<1||kind=="Company"&&(company==Guid.Empty||id!=company)||kind!="Company"&&company!=Guid.Empty)throw new InvalidOperationException("Invalid reference scope.");
  return store.WriteAsync(async token=>{
   var r=await store.Query<PurchasingCatalogReference>().SingleOrDefaultAsync(x=>x.Id==id,token);
   if(r!=null&&(r.TenantId!=tenant||r.CompanyId!=company||r.Kind!=kind))throw new InvalidOperationException("Reference identity cannot move scope or kind.");
   if(r!=null&&(r.Version>version||(r.Version==version&&!ProjectionSourceGuards.AllowEqualVersionCorrection(context,"Purchasing.Common",actualMessage))))return false;
   if(r==null){r=new PurchasingCatalogReference{Id=id,TenantId=tenant,CompanyId=company,Kind=kind};store.Add(r);}
   r.Code=code;r.Name=name;r.IsActive=active;r.IsDeleted=deleted;r.Version=version;r.ModifiedAt=timestamp;r.ObservedAt=DateTimeOffset.UtcNow;
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
public sealed class PurchasingScopeReferenceHandler(IModuleStore<PurchasingCommonModule> store, IProjectionExecutionContext? context = null):IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Company"?Task.CompletedTask:PurchasingReferenceProjection.Apply(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Kind,m.Code,m.Name,m.IsActive,m.IsDeleted,m.Timestamp,ct,context,m);
}
public sealed class PurchasingCurrencyReferenceHandler(IModuleStore<PurchasingCommonModule> store, IProjectionExecutionContext? context = null):IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
 public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Currency"?Task.CompletedTask:PurchasingReferenceProjection.Apply(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Kind,m.Code,m.Name,m.IsActive,m.IsDeleted,m.Timestamp,ct,context,m);
}
public sealed class PurchasingUomReferenceHandler(IModuleStore<PurchasingCommonModule> store, IProjectionExecutionContext? context = null):IIntegrationEventHandler<InventoryReferenceChangedV1>
{
 public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Uom"?Task.CompletedTask:PurchasingReferenceProjection.Apply(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Kind,m.Code,m.Name,m.IsActive,m.IsDeleted,m.Timestamp,ct,context,m);
}
