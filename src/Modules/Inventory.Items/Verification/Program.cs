using OberstoneERP.Modules.Inventory.Items.Queries;
using OberstoneERP.Modules.Inventory.Items.Commands;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
var store=new TestStore();var scope=new TestScope();var service=new PartSetupService(store,scope);
static DefaultHttpContext Context(long? version=null){var context=new DefaultHttpContext();if(version.HasValue)context.Request.Headers.IfMatch=$"\"{version}\"";return context;}
static void Check(bool condition,string name){if(!condition)throw new Exception(name);Checks.Count++;Console.WriteLine("PASS "+name);}
static async Task Fail(Func<Task> action,int status,string name){try{await action();throw new Exception("Expected error "+name);}catch(ApiException e){Check(e.Status==status,name);}}
var currency=Guid.NewGuid();store.Add(new ItemReference{Id=currency,TenantId=scope.TenantId,CompanyId=Guid.Empty,Kind="Currency",IsActive=true,SourceVersion=1,ObservedAt=DateTimeOffset.UtcNow});var uom=Guid.NewGuid();var group=(await new CreatePartGroupHandler(store, scope, service).CreateAsync(new("RAW","Raw materials"), default)).Id;store.Events.Clear();var part=await new CreatePartHandler(store, scope, service).CreateAsync(new(" p-100 ","Purchased stock",group,uom), default);
Check(part.PartNumber=="P-100"&&part.SetupStatus=="Draft"&&!part.Validation.IsReady,"draft allows unresolved references; code normalized");
Check(store.Events.Count==1&&store.Events[0] is PartChangedV1,"part snapshot staged in transaction");
await Fail(()=>new ActivatePartHandler(store, scope, service).ActivateAsync(part.Id,Context(part.Version),default),422,"unknown references block activation");
await Fail(()=>new UpdatePartHandler(store, scope, service).UpdateAsync(part.Id,new("P-100","Changed",group,uom),Context(),default),428,"missing If-Match rejected");
await Fail(()=>new UpdatePartHandler(store, scope, service).UpdateAsync(part.Id,new("P-100","Changed",group,uom),Context(99),default),412,"stale If-Match rejected");
var changed=await new UpdatePartHandler(store, scope, service).UpdateAsync(part.Id,new("P-100","Changed",group,Guid.NewGuid()),Context(part.Version),default);
Check(changed.Version==2,"draft base UOM editing allowed before activation");
var revision=await new CreatePartRevisionHandler(store, scope, service).CreateAsync(part.Id,new(" a ","spec",new DateOnly(2030,1,1)),Context(changed.Version),default);
Check(revision.RevisionCode=="A"&&revision.Status=="Draft","revision created with normalized code");
await Fail(()=>new ReleasePartRevisionHandler(store, scope, service).ReleaseAsync(part.Id,revision.Id,new(),Context(revision.Version),default),409,"cannot release draft");
revision=await new SubmitPartRevisionHandler(store, scope, service).SubmitAsync(part.Id,revision.Id,new(),Context(revision.Version),default);
revision=await new ApprovePartRevisionHandler(store, scope, service).ApproveAsync(part.Id,revision.Id,new(),Context(revision.Version),default);
Check(revision.ApprovedBy==scope.UserId,"approval identity comes from request scope");
await Fail(()=>new ReleasePartRevisionHandler(store, scope, service).ReleaseAsync(part.Id,revision.Id,new(),Context(revision.Version),default),422,"release blocks unknown scope/UOM evidence");
store.Add(new ItemReference{Id=scope.CompanyId,TenantId=scope.TenantId,CompanyId=scope.CompanyId,Kind="Company",CurrencyId=currency,IsActive=true,SourceVersion=1,ObservedAt=DateTimeOffset.UtcNow});store.Add(new ItemReference{Id=changed.BaseUomId,TenantId=scope.TenantId,CompanyId=Guid.Empty,Kind="Uom",IsActive=true,SourceVersion=1,ObservedAt=DateTimeOffset.UtcNow,UomClass=0});
revision=await new ReleasePartRevisionHandler(store, scope, service).ReleaseAsync(part.Id,revision.Id,new(),Context(revision.Version),default);
Check(new GetEffectivePartRevisionHandler(service, scope).Effective(part.Id,new DateOnly(2029,1,1))==null,"scheduled release not current before effectivity");
Check(new GetEffectivePartRevisionHandler(service, scope).Effective(part.Id,new DateOnly(2030,1,1))?.Id==revision.Id,"half-open effectivity selects released default");
await Fail(()=>new UpdatePartRevisionHandler(store, scope, service).UpdateAsync(part.Id,revision.Id,new("A","mutated"),Context(revision.Version),default),422,"released specifications immutable");
var clone=await new ClonePartRevisionHandler(store, scope, service).CloneAsync(part.Id,revision.Id,new(Code:"B"),Context(revision.Version),default);
Check(clone.Status=="Draft"&&clone.ClonedFromRevisionId==revision.Id,"revision clone keeps provenance and resets approval");
var refHandler=new ItemsScopeReferenceHandler(store);var referenceId=Guid.NewGuid();
await refHandler.HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=referenceId,Version=5,Kind="Site",Code="S",Name="Site",IsActive=false});
await refHandler.HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=referenceId,Version=2,Kind="Site",Code="S",Name="Old",IsActive=true});
Check(store.Query<ItemReference>().Single(x=>x.Id==referenceId).SourceVersion==5&&!store.Query<ItemReference>().Single(x=>x.Id==referenceId).IsActive,"stale events cannot resurrect tombstone");
var bootstrap=await service.Bootstrap(new("Part"),default);Check(bootstrap.Published==1,"bounded bootstrap republishes existing own snapshots");
var ready=await new CreatePartHandler(store, scope, service).CreateAsync(new("P-READY","Ready part",group,uom), default);
var siteId=Guid.NewGuid();var warehouseId=Guid.NewGuid();var siteAssignment=Guid.NewGuid();
foreach(var r in new[]{new ItemReference{Id=scope.CompanyId,Kind="Company",CompanyId=scope.CompanyId},new ItemReference{Id=uom,Kind="Uom",CompanyId=Guid.Empty,UomClass=0},new ItemReference{Id=siteId,Kind="Site",CompanyId=scope.CompanyId,ParentId=scope.CompanyId},new ItemReference{Id=warehouseId,Kind="Warehouse",CompanyId=scope.CompanyId,SiteId=siteId},new ItemReference{Id=ready.Id,Kind="Accounting",CompanyId=scope.CompanyId,IsReady=true,PartSourceVersion=ready.Version,EffectiveFrom=DateOnly.FromDateTime(DateTime.UtcNow),EffectiveTo=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)},new ItemReference{Id=Guid.NewGuid(),Kind="Costing",CompanyId=scope.CompanyId,PartId=ready.Id,IsReady=true,PartSourceVersion=ready.Version}}){r.TenantId=scope.TenantId;r.IsActive=true;r.SourceVersion=1;r.ObservedAt=DateTimeOffset.UtcNow;if(!store.Query<ItemReference>().Any(x=>x.Id==r.Id))store.Add(r);}
store.Add(new ItemSite{Id=siteAssignment,TenantId=scope.TenantId,CompanyId=scope.CompanyId,ItemId=ready.Id,SiteId=siteId});store.Add(new ItemWarehouse{Id=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,ItemId=ready.Id,ItemSiteId=siteAssignment,WarehouseId=warehouseId});
FinanceCost(ready);ready=await new ActivatePartHandler(store, scope, service).ActivateAsync(ready.Id,Context(ready.Version),default);Check(ready.SetupStatus=="Active","activation succeeds only with real scoped catalog and exact finance/costing evidence");
await Fail(()=>new UpdatePartHandler(store, scope, service).UpdateAsync(ready.Id,new("P-READY","Ready part",group,Guid.NewGuid()),Context(ready.Version),default),409,"previously activated UOM changes require usage evidence");
await Fail(()=>new CreatePartHandler(store, scope, service).CreateAsync(new("BAD-QTY","Bad quantity",group,uom,OrderMultipleQuantity:0), default),422,"save errors reject invalid quantities");
var manufactured=await new CreatePartHandler(store, scope, service).CreateAsync(new("M-100","Manufactured",group,uom,ItemType:"Manufactured"), default);
var productionSiteAssignment=Guid.NewGuid();store.Add(new ItemSite{Id=productionSiteAssignment,TenantId=scope.TenantId,CompanyId=scope.CompanyId,ItemId=manufactured.Id,SiteId=siteId,IsManufacturable=true});store.Add(new ItemWarehouse{Id=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,ItemId=manufactured.Id,ItemSiteId=productionSiteAssignment,WarehouseId=warehouseId});
void FinanceCost(PartDto p)
{
    var accounting=store.Query<ItemReference>().SingleOrDefault(x=>x.Kind=="Accounting"&&x.Id==p.Id);if(accounting==null){accounting=new ItemReference{Id=p.Id,TenantId=scope.TenantId,CompanyId=scope.CompanyId,Kind="Accounting",IsActive=true,IsReady=true,SourceVersion=1};store.Add(accounting);}accounting.PartSourceVersion=p.Version;accounting.PartTypeSourceVersion=p.Version;accounting.Code=p.ItemType;accounting.Name=p.ProductType;accounting.CompanySourceVersion=1;accounting.CurrencyId=currency;accounting.CurrencySourceVersion=1;accounting.EffectiveFrom=DateOnly.FromDateTime(DateTime.UtcNow);accounting.EffectiveTo=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
    var cost=store.Query<ItemReference>().SingleOrDefault(x=>x.Kind=="Costing"&&x.PartId==p.Id);if(cost==null){cost=new ItemReference{Id=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Kind="Costing",PartId=p.Id,IsActive=true,IsReady=true,SourceVersion=1};store.Add(cost);}cost.PartSourceVersion=p.Version;
}
FinanceCost(manufactured);await Fail(()=>new ActivatePartHandler(store, scope, service).ActivateAsync(manufactured.Id,Context(manufactured.Version),default),422,"manufacturing activation blocks unknown method evidence");
var methodId=Guid.NewGuid();var bomId=Guid.NewGuid();var routingId=Guid.NewGuid();var methodFamilyId=Guid.NewGuid();var methodReleased=new ItemsMethodReleasedHandler(store);var methodReady=new ItemsMethodReadinessHandler(store);var methodRetired=new ItemsMethodRetiredHandler(store);
EvidenceV1[] Proof(PartDto p,Guid? revisionId=null,long revisionVersion=0)
{
    var values=new List<EvidenceV1>{new("Part",p.Id,p.Version,p.Version,DateTimeOffset.UtcNow),new("Uom",p.BaseUomId,1,1,DateTimeOffset.UtcNow),new("Bom",bomId,1,1,DateTimeOffset.UtcNow),new("Routing",routingId,1,1,DateTimeOffset.UtcNow)};if(revisionId.HasValue)values.Add(new("Revision",revisionId.Value,revisionVersion,revisionVersion,DateTimeOffset.UtcNow));return values.ToArray();
}
ManufacturingMethodReleasedV1 Release(PartDto p,Guid id,bool isDefault=true,Guid? revisionId=null,DateOnly? from=null,long revisionSourceVersion=0)=>new(){ TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=id,Version=1,MethodId=methodFamilyId,PartId=p.Id,RevisionId=revisionId,PartSourceVersion=p.Version,RevisionSourceVersion=revisionSourceVersion,Code="METHOD",OutputUomId=p.BaseUomId,OutputBaseQuantity=1m,OutputToPartBaseFactor=1m,BomVersionId=bomId,BomSourceVersion=1,RoutingVersionId=routingId,RoutingSourceVersion=1,EffectiveFrom=from??DateOnly.FromDateTime(DateTime.UtcNow),IsDefault=isDefault,ProductionPolicy="Manufactured"};
MethodReadinessChangedV1 Ready(PartDto p,Guid id,long source,bool isReady=true,Guid? revisionId=null,long revisionVersion=0)=>new(){TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=id,Version=source,PartId=p.Id,RevisionId=revisionId,PartSourceVersion=p.Version,RevisionSourceVersion=revisionVersion,IsReady=isReady,Evidence=Proof(p,revisionId,revisionVersion)};
var legacyMethod=Guid.NewGuid();await methodReleased.HandleAsync(Release(manufactured,legacyMethod) with {OutputUomId=Guid.Empty,OutputBaseQuantity=0,OutputToPartBaseFactor=0});await methodReady.HandleAsync(Ready(manufactured,legacyMethod,1));Check(!new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"legacy method output scalars are unknown, never inferred as ready");await methodRetired.HandleAsync(new(){TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=legacyMethod,Version=2,PartId=manufactured.Id,Reason="Replaced with validated output"});
await methodReleased.HandleAsync(Release(manufactured,methodId));await methodReady.HandleAsync(Ready(manufactured,methodId,1));Check(new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"real released default + exact source vectors allow manufacturing readiness");
await Fail(()=>new UpdatePartHandler(store, scope, service).UpdateAsync(manufactured.Id,new("M-100","Manufactured",group,Guid.NewGuid(),ItemType:"Manufactured"),Context(manufactured.Version),default),409,"draft UOM cannot change after any method release snapshot exists");
var alternate=Guid.NewGuid();await methodReady.HandleAsync(Ready(manufactured,alternate,10,false));Check(new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"draft alternate cannot overwrite released default readiness");
await methodReleased.HandleAsync(Release(manufactured,alternate,false));Check(new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"nondefault released alternate cannot mask default selection");
await methodReady.HandleAsync(Ready(manufactured,methodId,2,false));Check(!new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"method readiness invalidation blocks activation");await methodReady.HandleAsync(Ready(manufactured,methodId,3));
manufactured=await new ActivatePartHandler(store, scope, service).ActivateAsync(manufactured.Id,Context(manufactured.Version),default);Check(manufactured.SetupStatus=="Active","non-revision-tracked manufactured stock activates with real evidence");
Check(!new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"activation never reuses stale prior part-version evidence");FinanceCost(manufactured);await methodReady.HandleAsync(Ready(manufactured,methodId,4));Check(new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"new exact source evidence clears activation lag");
await methodRetired.HandleAsync(new(){TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=methodId,Version=5,PartId=manufactured.Id,Reason="Obsolete"});await methodReleased.HandleAsync(Release(manufactured,methodId));await methodReady.HandleAsync(Ready(manufactured,methodId,6));Check(!new ValidatePartHandler(service, scope).ValidatePart(manufactured.Id).Validation.IsReady,"obsolete method cannot be resurrected by delayed release/readiness");
var manufacturedRevision=await new CreatePartHandler(store, scope, service).CreateAsync(new("M-REV","Manufactured revision",group,uom,ItemType:"Manufactured",RevisionControl:"RevisionOptional"), default);
var mr=await new CreatePartRevisionHandler(store, scope, service).CreateAsync(manufacturedRevision.Id,new("A","spec",new DateOnly(2030,1,1)),Context(manufacturedRevision.Version),default);mr=await new SubmitPartRevisionHandler(store, scope, service).SubmitAsync(manufacturedRevision.Id,mr.Id,new(),Context(mr.Version),default);mr=await new ApprovePartRevisionHandler(store, scope, service).ApproveAsync(manufacturedRevision.Id,mr.Id,new(),Context(mr.Version),default);
await Fail(()=>new ReleasePartRevisionHandler(store, scope, service).ReleaseAsync(manufacturedRevision.Id,mr.Id,new(),Context(mr.Version),default),422,"manufactured revision cannot release before method evidence");manufacturedRevision=new ValidatePartHandler(service, scope).ValidatePart(manufacturedRevision.Id);var revisionMethod=Guid.NewGuid();await methodReleased.HandleAsync(Release(manufacturedRevision,revisionMethod,true,mr.Id,new DateOnly(2030,1,1),mr.Version));await methodReady.HandleAsync(Ready(manufacturedRevision,revisionMethod,1,true,mr.Id,mr.Version));mr=await new ReleasePartRevisionHandler(store, scope, service).ReleaseAsync(manufacturedRevision.Id,mr.Id,new(),Context(mr.Version),default);Check(mr.Status=="Released","approved parent -> actual method evidence -> revision release avoids circular gating");
var required=await new CreatePartHandler(store, scope, service).CreateAsync(new("M-REQ","Revision required inventory",group,uom,ItemType:"Manufactured",RevisionControl:"RevisionRequired"), default);Check(required.Validation.Issues.Any(x=>x.Field=="revisionControl"&&x.Code=="FeatureNotAvailable"),"revision-required stock remains blocked without movement capability proof");
var before=store.Query<Item>().Count();var eventsBefore=store.Events.Count;var validation=service.ValidateDraft(new("DRY","Dry run",group,Guid.NewGuid()));Check(!validation.IsReady&&store.Query<Item>().Count()==before&&store.Events.Count==eventsBefore,"unsaved dry-run validation has no persistence/publication effects");
Check(service.ValidateDraft(new("PRECISION","Precision",group,uom,MinimumOrderQuantity:0.00001m)).Issues.Any(x=>x.Field=="minimumOrderQuantity"&&x.Code=="InvalidPrecision"),"quantity precision is validated with field path before DB rounding");
var legacyPartId=Guid.NewGuid();store.Add(new Item{Id=legacyPartId,TenantId=scope.TenantId,CompanyId=scope.CompanyId,ItemGroupId=group,BaseUomId=uom,ItemNumber="LEGACY",Name="Legacy",Version=1});await Fail(()=>new UpdatePartHandler(store, scope, service).UpdateAsync(legacyPartId,new("LEGACY","Legacy",group,Guid.NewGuid()),Context(1),default),409,"legacy draft flag never certifies historical inventory as unused");
await Fail(()=>service.Action(ready.Id,"Lifecycle",new(Reason:"Schedule",LifecycleStatus:"PhaseOut",EffectiveDate:DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),Context(ready.Version),default),422,"future lifecycle scheduling is not silently applied early");
foreach (var action in new[] { "Deactivate", "Archive" })
    await Fail(() => service.Action(manufactured.Id, action, new(Reason: "Bypass"), Context(manufactured.Version), default),
        404, $"legacy dispatch cannot {action} a part");
scope.Allow=false;await Fail(()=>new CreatePartHandler(store, scope, service).CreateAsync(new("DENIED","No",group,uom), default),403,"command permission enforced");
Console.WriteLine($"Inventory.Items domain verification complete: {Checks.Count} cases passed (domain-only stage accessed no database).");
await InventoryItemsVerification.SqliteVerification.Run();
static class Checks { public static int Count; }
sealed class TestScope:IRequestScope{public Guid TenantId{get;}=Guid.NewGuid();public Guid CompanyId{get;}=Guid.NewGuid();public Guid UserId{get;}=Guid.NewGuid();public bool Allow{get;set;}=true;public bool HasPermission(string permission)=>Allow;}
sealed class TestStore:IModuleStore<InventoryItemsModule>
{
    private readonly List<object> rows=[];public List<IIntegrationEvent> Events{get;}=[];private bool writing;
    public IQueryable<T> Query<T>()where T:class=>rows.OfType<T>().AsQueryable();public void Add<T>(T entity)where T:class=>rows.Add(entity);public void Remove<T>(T entity)where T:class=>rows.Remove(entity);
    public async Task<TResult> WriteAsync<TResult>(Func<CancellationToken,Task<TResult>> action,CancellationToken ct=default){writing=true;try{return await action(ct);}finally{writing=false;}}
    public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){if(!writing)throw new Exception("Outbox requires transaction");Events.Add(message);return Task.CompletedTask;}
    public Task SaveChangesAsync(CancellationToken ct=default)=>Task.CompletedTask;
}
