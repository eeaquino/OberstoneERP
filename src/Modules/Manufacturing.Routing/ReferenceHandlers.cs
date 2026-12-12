using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing;
public sealed class RoutingReferenceWriter(IModuleStore<RoutingModule> store,IProjectionExecutionContext? projectionContext=null)
{
 public Task Apply<T>(T m,Guid tenant,Guid company,Guid id,long version,Guid eventId,string owner,string kind,string code,string name,bool active,CancellationToken ct) where T:IIntegrationEvent
 {
  var generation=RoutingProjectionScope.Generation(projectionContext,tenant,company,writing:true);
  return store.WriteAsync(async token=>{
 if(tenant==Guid.Empty||id==Guid.Empty||version<=0||eventId==Guid.Empty)throw new InvalidOperationException("Invalid reference envelope.");
 var r=await store.Query<RoutingReference>().SingleOrDefaultAsync(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Owner==owner&&x.Kind==kind&&x.SourceId==id,token);
 var allowEqual=ProjectionSourceGuards.AllowEqualVersionCorrection(projectionContext,"Manufacturing.Routing",m);
 if(r!=null&&(r.SourceVersion>version||r.SourceVersion==version&&!allowEqual))return false;
 if(r==null){r=new(){Id=Guid.CreateVersion7(),GenerationId=generation,TenantId=tenant,CompanyId=company,Owner=owner,Kind=kind,SourceId=id,CreatedAt=DateTimeOffset.UtcNow};store.Add(r);}
 r.SourceVersion=version;r.Version=version;r.SourceTimestamp=m.Timestamp;r.EventId=eventId;r.ObservedAt=DateTimeOffset.UtcNow;r.ModifiedAt=r.ObservedAt;r.IsActive=active;r.Code=code;r.Name=name;r.Json=JsonSerializer.Serialize(m);await store.SaveChangesAsync(token);return true;},ct);
 }
}
public sealed class RoutingSupplierHandler(RoutingReferenceWriter w):IIntegrationEventHandler<SupplierReferenceChangedV1>{public Task HandleAsync(SupplierReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Purchasing","Supplier",m.Code,m.Name,m.IsActive&&!m.IsDeleted,ct);}
public sealed class RoutingSupplierServiceHandler(RoutingReferenceWriter w):IIntegrationEventHandler<SupplierServiceReferenceChangedV1>{public Task HandleAsync(SupplierServiceReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Purchasing","SupplierService",m.Code,m.Name,m.IsActive&&!m.IsDeleted,ct);}
public sealed class RoutingPartHandler(RoutingReferenceWriter w):IIntegrationEventHandler<PartChangedV1>{public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Items","Part",m.PartNumber,m.Name,m.IsActive,ct);}
public sealed class RoutingRevisionHandler(RoutingReferenceWriter w):IIntegrationEventHandler<RevisionReferenceChangedV1>{public Task HandleAsync(RevisionReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Items","Revision",m.RevisionCode,m.RevisionCode,m.IsActive,ct);}
public sealed class RoutingScopeHandler(RoutingReferenceWriter w):IIntegrationEventHandler<ScopeReferenceChangedV1>{public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Scope",m.Kind,m.Code,m.Name,m.IsActive&&!m.IsDeleted,ct);}
public sealed class RoutingInventoryHandler(RoutingReferenceWriter w):IIntegrationEventHandler<InventoryReferenceChangedV1>{public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Inventory",m.Kind,m.Code,m.Name,m.IsActive&&!m.IsDeleted,ct);}
public sealed class RoutingManufacturingHandler(RoutingReferenceWriter w):IIntegrationEventHandler<ManufacturingReferenceChangedV1>{public Task HandleAsync(ManufacturingReferenceChangedV1 m,CancellationToken ct=default)=>w.Apply(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.EventId,"Manufacturing",m.Kind,m.Code,m.Name,m.IsActive&&!m.IsDeleted,ct);}
