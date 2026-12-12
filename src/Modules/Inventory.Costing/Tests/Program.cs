using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.Costing.Entities;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using System.Text.Json;

using var connection=new SqliteConnection("Data Source=:memory:");connection.Open();
using var db=new TestDb(new DbContextOptionsBuilder<TestDb>().UseSqlite(connection).Options);db.Database.EnsureCreated();
var scope=new Scope();var store=new Store(db);var service=new CostingService(store,scope);var part=Guid.NewGuid();var uom=Guid.NewGuid();var currency=Guid.NewGuid();var date=new DateOnly(2026,1,1);
void Assert(bool condition,string name){if(!condition)throw new Exception("FAILED: "+name);Console.WriteLine("PASS "+name);}
async Task Failure(Func<Task> action,int status,string name){try{await action();throw new Exception("Expected rejection: "+name);}catch(ApiException e){Assert(e.Status==status,name);}}
DefaultHttpContext Context(long? version=null){var ctx=new DefaultHttpContext();if(version.HasValue)ctx.Request.Headers.IfMatch=$"\"{version}\"";return ctx;}
void Ref(Guid id,string kind,Guid company,Guid? parent=null)=>db.Add(new CostingCatalogReference{Id=id,TenantId=scope.TenantId,CompanyId=company,Kind=kind,ParentId=parent,IsActive=true,ObservedAt=DateTimeOffset.UtcNow});
Ref(scope.CompanyId,"Company",scope.CompanyId);Ref(uom,"Uom",Guid.Empty);Ref(currency,"Currency",Guid.Empty);db.Add(new CostingPartReference{Id=part,TenantId=scope.TenantId,CompanyId=scope.CompanyId,Version=1,CostingIdentityVersion=1,ItemType="Purchased",ProductType="Stock",SerialTracking="None",LotTracking="None",RevisionControl="None",BaseUomId=uom,SetupStatus="Draft",LifecycleStatus="Active",Number="P",ObservedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();
var body=new PolicySave(part,null,null,"Override","StandardCosting",currency,date,null,1);
var policy=await service.SavePolicy(null,body,Context(),default);Assert(policy.Validation.IsReady,"draft validates local owner projections");Assert(!store.Events.OfType<CostReadinessChangedV1>().Last().IsReady,"draft policy never claims readiness");
await Failure(()=>service.PolicyAction(policy.Id,true,Context(),default),428,"approval requires If-Match");
await Failure(()=>service.PolicyAction(policy.Id,true,Context(99),default),412,"stale ETag rejected");
policy=await service.PolicyAction(policy.Id,true,Context(policy.Version),default);Assert(policy.Status=="Approved","policy approval");Assert(!store.Events.OfType<CostReadinessChangedV1>().Last().IsReady,"standard policy needs approved costs");
var costBody=new CostSave(part,policy.Id,policy.Version,1," fy26 ",currency,uom,date,null,3,2,1,4,0,0);
var cost=await service.SaveCost(null,costBody,Context(),default);Assert(cost.TotalCost==10&&cost.Values.VersionCode=="FY26","existing standard-cost identity computes normalized buckets");
cost=await service.CostAction(cost.Id,true,Context(cost.Version),default);var readiness=store.Events.OfType<CostReadinessChangedV1>().Last();Assert(readiness.IsReady&&readiness.PartSourceVersion==1&&readiness.PolicyVersion==policy.Version&&readiness.StandardCostSourceVersion==cost.Version,"exact source evidence published with approved costs");
Assert(service.EffectiveCost(new(part,null,null,date)).Cost?.Id==cost.Id,"effective dated cost summary selects exact approved source");
await Failure(()=>service.SaveCost(cost.Id,costBody,Context(cost.Version),default),409,"approved costs immutable");
await Failure(()=>service.CostAction(cost.Id,false,Context(cost.Version),default),409,"approved cost archive forbidden");
await Failure(()=>service.SaveCost(null,costBody with{VersionCode="BAD",CurrencyId=Guid.Empty},Context(),default),422,"cost currency required");
await Failure(()=>service.SaveCost(null,costBody with{VersionCode="BAD",MaterialCost=-1},Context(),default),422,"negative buckets rejected");
var before=db.StandardCosts.Count();var unknown=service.Estimate(new(part,null,null,date,2,currency,Components:[new("Labor",null,1,null,currency,1)]));Assert(unknown.Total==null&&!unknown.Validation.IsReady&&unknown.Validation.Issues.Any(x=>x.Code=="RateUnavailable"),"unknown rates block rather than fake zero");
var estimate=service.Estimate(new(part,null,null,date,2,currency,Components:[new("Material",part,3,4,currency,cost.Version)]));Assert(estimate.Total==24&&estimate.Validation.IsReady,"explicit draft rates estimate components");Assert(db.StandardCosts.Count()==before,"estimate does not write standard costs");
var badCurrency=service.Estimate(new(part,null,null,date,1,Guid.NewGuid(),Components:[new("Material",part,1,2,currency,1)]));Assert(badCurrency.Total==null,"missing FX blocks estimate");
var site=Guid.NewGuid();var warehouse=Guid.NewGuid();Ref(site,"Site",scope.CompanyId);Ref(warehouse,"Warehouse",scope.CompanyId,site);await db.SaveChangesAsync();
var inherited=await service.SavePolicy(null,body with{SiteId=site,WarehouseId=warehouse,Mode="Inherit",CurrencyId=Guid.Empty},Context(),default);inherited=await service.PolicyAction(inherited.Id,true,Context(inherited.Version),default);var resolved=service.Resolve(new(part,site,warehouse,date));Assert(resolved.Policy?.Id==policy.Id&&resolved.InheritanceChain.Count==2,"explicit inherited warehouse policy resolves company source");
var hydrated=service.ListPolicies(new(){Ids=inherited.Id.ToString(),PageSize=999});Assert(hydrated.PageSize==100&&hydrated.Items.Count==1,"bounded ID hydration");
var other=new CostingService(store,new Scope{TenantId=Guid.NewGuid(),CompanyId=scope.CompanyId});await Failure(()=>Task.FromResult(other.GetCost(cost.Id,Context())),404,"cross-tenant detail hidden");scope.Allowed=false;await Failure(()=>Task.FromResult(service.GetCost(cost.Id,Context())),403,"read permission enforced");scope.Allowed=true;
var writer=new CostingReferenceWriter(store);var handler=new CostingPartHandler(writer);var eventId=Guid.NewGuid();PartChangedV1 Event(long version,string name)=>new(){EventId=eventId,TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=part,Version=version,PartNumber="P",Name=name,ItemType="Purchased",ProductType="Stock",SetupStatus="Draft",LifecycleStatus="Active",BaseUomId=uom,RevisionControl="None",SerialTracking="None",LotTracking="None",IsActive=false};
await handler.HandleAsync(Event(2,"New") with{SetupStatus="Active",IsActive=true});Assert(!store.Events.OfType<CostReadinessChangedV1>().Last().IsReady,"part change invalidates readiness");var count=store.Events.Count;await handler.HandleAsync(Event(2,"Duplicate"));Assert(store.Events.Count==count,"durable handler replay deduplicated");await handler.HandleAsync(Event(1,"Old") with{EventId=Guid.NewGuid()});Assert(db.Parts.Single(x=>x.Id==part).Name=="New","stale part snapshot ignored");
var policyNotice=store.Events.OfType<CostingPolicyChangedV1>().Last(x=>x.PolicyId==policy.Id);Assert(policyNotice.IsActive&&policyNotice.PartSourceVersion==2,"part change republishes current-source finance costing policy");await service.Revalidate(policy.Id,Context(policy.Version),default);var currentEvidence=store.Events.OfType<CostReadinessChangedV1>().Last(x=>x.PolicyId==policy.Id);Assert(currentEvidence.IsReady&&currentEvidence.PartSourceVersion==2&&service.GetCost(cost.Id,Context()).Values.PartSourceVersion==1,"non-cost identity change revalidates current part evidence without mutating approved cost source");
var receiptCount=db.Receipts.Count();store.FailPublish=true;try{await handler.HandleAsync(Event(3,"Rollback") with{EventId=Guid.NewGuid()});throw new Exception("Expected rollback");}catch(InvalidOperationException){}store.FailPublish=false;Assert(db.Parts.Single(x=>x.Id==part).Version==2&&db.Receipts.Count()==receiptCount,"projection/outbox/receipt rollback together on relational transaction");
var manufacturedId=Guid.NewGuid();var snapshot=new BomSnapshotV1(manufacturedId,Guid.NewGuid(),part,null,null,"BOM","A",date,null,1,uom,1,"Manufacturing",[new BomComponentSnapshotV1(Guid.NewGuid(),10,part,null,"Effective",uom,2,0,0,false,false,"Material",null,[])]);var bomHandler=new CostingBomReleasedHandler(writer);await bomHandler.HandleAsync(new BomVersionReleasedV1{TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=manufacturedId,Version=1,BomFamilyId=snapshot.BomFamilyId,PartId=part,VersionLabel="A",EffectiveFrom=date,SnapshotJson=JsonSerializer.Serialize(snapshot),SourceVersions=[]});var manufacturedEstimate=service.Estimate(new(part,null,null,date,3,currency,manufacturedId));Assert(manufacturedEstimate.Components.Count==1&&manufacturedEstimate.Total==60,"released BOM fractions and own approved component rates estimate material");
Assert(!service.ValidateDraftCost(costBody with{MaterialCost=-1}).IsReady,"unsaved cost validation rejects invalid buckets");
Assert(!service.Resolve(new(part,Guid.NewGuid(),null,date)).Validation.IsReady,"unknown scope cannot silently fall through");
using(var concurrent=new TestDb(new DbContextOptionsBuilder<TestDb>().UseSqlite(connection).Options)) {var first=db.Parts.Single(x=>x.Id==part);var second=concurrent.Parts.Single(x=>x.Id==part);first.ArbitrationVersion++;second.ArbitrationVersion++;await db.SaveChangesAsync();try{await concurrent.SaveChangesAsync();throw new Exception("Expected concurrency exception");}catch(DbUpdateConcurrencyException){Assert(true,"per-part approval arbitration detects relational races");}}
var model=db.Model;Assert(model.GetEntityTypes().All(x=>x.ClrType.Assembly==typeof(InventoryCostingModule).Assembly || x.ClrType==typeof(Outbox)),"setup model contains only costing-owned tables");
await RateAcceptance.Run(db,store,scope,service,writer,part,currency,date,snapshot,Assert);
await AdjustmentTypeAcceptance.Run(db,store,scope,Assert);
await SubcontractAcceptance.Run(db,store,scope,service,writer,part,currency,date,snapshot,Assert);
await handler.HandleAsync(Event(3,"Changed UOM") with{EventId=Guid.NewGuid(),BaseUomId=Guid.NewGuid()});await service.Revalidate(policy.Id,Context(policy.Version),default);Assert(!store.Events.OfType<CostReadinessChangedV1>().Last(x=>x.PolicyId==policy.Id).IsReady,"cost-relevant identity change cannot revalidate historical pins");
Console.WriteLine("All costing slice tests passed (disposable SQLite; no application DB touched).");

sealed class Scope:IRequestScope {public Guid TenantId{get;init;}=Guid.NewGuid();public Guid CompanyId{get;init;}=Guid.NewGuid();public Guid UserId{get;}=Guid.NewGuid();public bool Allowed{get;set;}=true;public bool HasPermission(string p)=>Allowed;}
sealed class Outbox {public Guid Id{get;set;} public string Body{get;set;}="";}
sealed class TestDb(DbContextOptions<TestDb> options):DbContext(options)
{
 public DbSet<StandardCostVersion> StandardCosts=>Set<StandardCostVersion>();public DbSet<CostingPartReference> Parts=>Set<CostingPartReference>();public DbSet<CostingReceipt> Receipts=>Set<CostingReceipt>();
 protected override void OnModelCreating(ModelBuilder b){b.AddInventoryCostingSetupEntities();new StandardCostVersionConfiguration().Configure(b.Entity<StandardCostVersion>());b.Entity<StandardCostVersion>().Ignore(x=>x.RowVersion);new CostAdjustmentTypeConfiguration().Configure(b.Entity<CostAdjustmentType>());b.Entity<CostAdjustmentType>().Ignore(x=>x.RowVersion);new CostAdjustmentConfiguration().Configure(b.Entity<CostAdjustment>());b.Entity<CostAdjustment>().Ignore(x=>x.RowVersion);b.Entity<Outbox>().HasKey(x=>x.Id);}
}
sealed class Store(TestDb db):IModuleStore<InventoryCostingModule>
{
 public List<IIntegrationEvent> Events{get;}=[];public bool FailPublish{get;set;} private bool writing;
 public IQueryable<T> Query<T>()where T:class {if(typeof(T).Assembly!=typeof(InventoryCostingModule).Assembly)throw new InvalidOperationException("Cross-owner query.");return db.Set<T>();}
 public void Add<T>(T entity)where T:class=>db.Add(entity);public void Remove<T>(T entity)where T:class=>db.Remove(entity);
 public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){using var tx=await db.Database.BeginTransactionAsync(ct);writing=true;var count=Events.Count;try{var value=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return value;}catch{await tx.RollbackAsync(ct);db.ChangeTracker.Clear();Events.RemoveRange(count,Events.Count-count);throw;}finally{writing=false;}}
 public Task PublishAsync(IIntegrationEvent m,CancellationToken ct=default){if(!writing||FailPublish)throw new InvalidOperationException("Outbox failure.");Events.Add(m);db.Add(new Outbox{Id=m.EventId,Body=JsonSerializer.Serialize(m,m.GetType())});return Task.CompletedTask;}
 public async Task SaveChangesAsync(CancellationToken ct=default)=>await db.SaveChangesAsync(ct);
}
