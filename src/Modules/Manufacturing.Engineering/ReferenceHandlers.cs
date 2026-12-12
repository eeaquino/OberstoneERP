using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed class EngineeringPartHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<PartChangedV1>{public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Part",m.IsActive,m,ct,projectionContext);}
public sealed class EngineeringRevisionHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<RevisionReferenceChangedV1>{public Task HandleAsync(RevisionReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Revision",m.IsActive&&m.Status!="Obsolete",m,ct,projectionContext);}
public sealed class EngineeringBomReleasedHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<BomVersionReleasedV1>{public Task HandleAsync(BomVersionReleasedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Bom",true,m,ct,projectionContext,releasedFact:true);}
public sealed class EngineeringBomChangedHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<BomVersionChangedV1>{public Task HandleAsync(BomVersionChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Bom",m.IsActive&&(m.Status is "Active" or "Released"),m,ct,projectionContext,preserveSnapshot:true,eligibilityFact:true);}
public sealed class EngineeringRoutingReleasedHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<RoutingVersionReleasedV1>{public Task HandleAsync(RoutingVersionReleasedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Routing",true,m,ct,projectionContext,releasedFact:true);}
public sealed class EngineeringRoutingChangedHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<RoutingVersionChangedV1>{public Task HandleAsync(RoutingVersionChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Routing",m.IsActive&&m.IsReleased,m,ct,projectionContext,preserveSnapshot:true,eligibilityFact:true);}
public sealed class EngineeringManufacturingReferenceHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<ManufacturingReferenceChangedV1>{public Task HandleAsync(ManufacturingReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted,m,ct,projectionContext);}
public sealed class EngineeringScopeHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<ScopeReferenceChangedV1>{public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted,m,ct,projectionContext);}
public sealed class EngineeringBootstrapReferenceHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<BootstrapReferenceChangedV1>{public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted,m,ct,projectionContext);}
public sealed class EngineeringInventoryReferenceHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<InventoryReferenceChangedV1>{public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted,m,ct,projectionContext);}
public sealed class EngineeringSupplierReferenceHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<SupplierReferenceChangedV1>{public Task HandleAsync(SupplierReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Supplier",m.IsActive&&!m.IsDeleted&&m.Status=="Approved",m,ct,projectionContext);}
public sealed class EngineeringSupplierServiceReferenceHandler(IModuleStore<EngineeringModule> store,IProjectionExecutionContext? projectionContext=null):IIntegrationEventHandler<SupplierServiceReferenceChangedV1>{public Task HandleAsync(SupplierServiceReferenceChangedV1 m,CancellationToken ct=default)=>EngineeringReferenceWriter.Upsert(store,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"SupplierService",m.IsActive&&!m.IsDeleted&&m.Status=="Approved",m,ct,projectionContext);}
internal static class EngineeringReferenceWriter
{
 internal static Task Upsert<T>(IModuleStore<EngineeringModule> store,Guid eventId,Guid tenant,Guid company,Guid id,long version,DateTimeOffset observed,string kind,bool active,T message,CancellationToken ct,IProjectionExecutionContext? projectionContext=null,bool preserveSnapshot=false,bool releasedFact=false,bool eligibilityFact=false) where T:IIntegrationEvent
 {
  if(tenant==Guid.Empty||id==Guid.Empty||eventId==Guid.Empty||version<=0||company==Guid.Empty&&kind is not("Uom" or "Conversion" or "Currency" or "Tenant"))throw new ArgumentException("Invalid reference scope/version.");
  var generation=EngineeringProjectionScope.Generation(projectionContext,tenant,company,writing:true);
  var standby=projectionContext?.Current?.IsStandby==true;
  var allowEqual=ProjectionSourceGuards.AllowEqualVersionCorrection(projectionContext,"Manufacturing.Engineering",message);
  return store.WriteAsync(async token=>
  {
   var receiptName="Engineering.Reference."+kind+(eligibilityFact?".Status":releasedFact?".Release":".Snapshot");if(store.Query<EngineeringProjectionReceipt>().Any(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.EventId==eventId&&x.Handler==receiptName))return false;
   var row=store.Query<EngineeringReference>().SingleOrDefault(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id);if(row!=null&&(row.TenantId!=tenant||row.CompanyId!=company||row.Kind!=kind))throw new InvalidOperationException("Reference identity changed scope/kind.");
   if(row is not null&&(releasedFact&&version<row.ReleaseSnapshotSourceVersion||eligibilityFact&&version<row.EligibilitySourceVersion||!releasedFact&&!eligibilityFact&&version<row.SourceVersion))return false;
   // BOM/routing eligibility and executable release facts advance independently. An archive can
   // precede an older release snapshot: hydrate historical evidence without resurrecting eligibility.
   var nextSource=row?.SourceVersion??0;var nextActive=row?.IsActive??false;var nextEligibility=row?.EligibilitySourceVersion??0;var nextRelease=row?.ReleaseSnapshotSourceVersion??0;var writeSnapshot=false;var hasEffect=false;
   if(releasedFact)
   {
    if(version>nextRelease||allowEqual&&version==nextRelease){writeSnapshot=true;nextRelease=version;hasEffect=true;}
    if(version>nextSource){nextActive=active;nextSource=version;hasEffect=true;}
    else if(allowEqual&&version==nextSource&&nextEligibility<version){nextActive=active;hasEffect=true;} // Never revive a same/newer independent retirement.
   }
   else if(eligibilityFact)
   {
    if(version>nextEligibility||allowEqual&&version==nextEligibility){nextEligibility=version;hasEffect=true;}
    if(version>nextSource||allowEqual&&version==nextSource){nextSource=version;nextActive=active;hasEffect=true;}
    // A genuine same-version tombstone wins over a release/active notification in either order.
    else if(version==nextSource&&!active&&nextActive){nextActive=false;hasEffect=true;}
    if(!preserveSnapshot&&version>nextRelease){writeSnapshot=true;nextRelease=version;hasEffect=true;}
   }
   else if(version>nextSource||allowEqual&&version==nextSource){nextSource=version;nextActive=active;writeSnapshot=!preserveSnapshot;hasEffect=true;}
    else if(version==nextSource&&!active&&nextActive){nextActive=false;writeSnapshot=!preserveSnapshot;hasEffect=true;}
   if(!hasEffect)return false;
   if(row==null){row=new(){Id=id,GenerationId=generation,TenantId=tenant,CompanyId=company,Kind=kind,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}else row.Version++;
   row.IsActive=nextActive;row.SourceVersion=nextSource;row.EligibilitySourceVersion=nextEligibility;row.ReleaseSnapshotSourceVersion=nextRelease;row.ObservedAt=DateTimeOffset.UtcNow;row.ModifiedAt=DateTimeOffset.UtcNow;if(writeSnapshot)row.SnapshotJson=JsonSerializer.Serialize(message);if(eligibilityFact&&version==nextEligibility)row.EligibilitySnapshotJson=JsonSerializer.Serialize(message);
   store.Add(new EngineeringProjectionReceipt{Id=Guid.CreateVersion7(),GenerationId=generation,TenantId=tenant,CompanyId=company,EventId=eventId,Handler=receiptName,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow});
   // Flush inside the same transaction so relational projection queries see newly inserted snapshots.
   await store.SaveChangesAsync(token);
   if(standby)return true; // Foreign rows/facets only: no method counters, operations, readiness or publication.
   await InvalidateLiveMethods(store,tenant,company,eventId,projectionContext,token);
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
 // NORMAL delivery only. Standby replay has already returned after the pure foreign-row transaction.
 private static async Task InvalidateLiveMethods(IModuleStore<EngineeringModule> store,Guid tenant,Guid company,Guid eventId,IProjectionExecutionContext? projectionContext,CancellationToken ct)
 {
  if(projectionContext?.Current is {IsStandby:true} or {ReadOnly:true})throw new InvalidOperationException("Business invalidation is live-only.");
  // Global catalogs affect each consuming company; use persisted real actor authority, never HTTP claims.
  var methods=store.Query<ManufacturingMethodVersion>().Where(x=>x.TenantId==tenant&&(company==Guid.Empty||x.CompanyId==company)).ToArray();
  foreach(var v in methods)
  {
   var service=new EngineeringSetupService(store,new EngineeringActorContext(tenant,v.CompanyId,v.ModifiedBy,"PersistedMethodReleaseRequest"),projectionContext);
   if(v.Status=="Released"){v.Version++;v.ModifiedAt=DateTimeOffset.UtcNow;await service.Readiness(v,eventId,ct);}
   if(v.ReleaseOperationId.HasValue&&v.Status=="Approved"){var op=store.Query<EngineeringOperation>().Single(x=>x.TenantId==tenant&&x.CompanyId==v.CompanyId&&x.Id==v.ReleaseOperationId);if(op.Status is "Pending" or "WaitingForReferences")await service.Advance(v,op,ct);}
  }
 }
}
