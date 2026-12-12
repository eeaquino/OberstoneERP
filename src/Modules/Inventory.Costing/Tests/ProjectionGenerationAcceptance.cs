using System.Runtime.CompilerServices;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.Costing.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

static class ProjectionGenerationAcceptance
{
 [ModuleInitializer] public static void Initialize()=>Run().GetAwaiter().GetResult();
 static void Check(bool value,string name){if(!value)throw new Exception("FAILED generation: "+name);Console.WriteLine("PASS generation: "+name);}
 static async Task Run()
 {
  using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
  using var db=new GenerationDb(new DbContextOptionsBuilder<GenerationDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
  var tenant=Guid.NewGuid();var company=Guid.NewGuid();var company2=Guid.NewGuid();var old=Guid.NewGuid();var next=Guid.NewGuid();var part=Guid.NewGuid();var eventId=Guid.NewGuid();
  var context=new GenerationContext();var store=new GenerationStore(db,context,old);var writer=new CostingReferenceWriter(store,context);var handler=new CostingPartHandler(writer);
  PartChangedV1 Fact(long version,string name,Guid co)=>new(){EventId=eventId,TenantId=tenant,CompanyId=co,Id=part,Version=version,PartNumber="P",Name=name,SetupStatus="Active",LifecycleStatus="Active",ItemType="Purchased",ProductType="Stock",RevisionControl="None",SerialTracking="None",LotTracking="None",BaseUomId=Guid.NewGuid()};
  var policy=new PartCostingPolicy{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,PartId=part,Version=9,ReadinessVersion=14,Status="Approved"};
  var approved=new StandardCostVersion{Id=Guid.NewGuid(),CompanyId=company,ItemId=part,VersionCode="FROZEN",Status=CostVersionStatus.Approved,MaterialCost=17,TotalCost=17,PolicyVersion=9,PartSourceVersion=2,ApprovedAt=DateTime.UtcNow};
  var layer=new InventoryCostLayer{Id=Guid.NewGuid(),CompanyId=company,ItemId=part,RemainingQuantity=5,OriginalQuantity=6,RemainingCost=85,UnitCost=17};
  var snapshot=new InventoryValueSnapshot{Id=Guid.NewGuid(),CompanyId=company,ItemId=part,QuantityOnHand=5,UnitCost=17,TotalValue=85};
  db.AddRange(policy,approved,layer,snapshot);await db.SaveChangesAsync();
  await handler.HandleAsync(Fact(2,"Live",company));
  Check(db.Set<CostingPartReference>().Single().GenerationId==old,"null context uses store live pointer, not legacy");
  var baseline=JsonSerializer.Serialize(new{policy,approved,layer,snapshot});var outbox=db.Set<GenerationOutbox>().Count();var publishes=store.PublishCount;
  context.Current=new("Inventory.Costing",tenant,company,next,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1);
  await handler.HandleAsync(Fact(2,"Standby",company));
  Check(db.Set<CostingPartReference>().Count()==2,"same ID coexists in old and new generations");
  Check(db.Set<CostingReceipt>().Count()==2,"same event and handler receipt coexists across generations");
  Check(store.PublishCount==publishes&&db.Set<GenerationOutbox>().Count()==outbox,"standby publishes no messages or outbox");
  Check(JsonSerializer.Serialize(new{policy,approved,layer,snapshot})==baseline,"standby leaves business policy versions, approved economics, stock quantities and snapshots unchanged");
  await handler.HandleAsync(Fact(2,"Duplicate",company) with{EventId=Guid.NewGuid()});
  await handler.HandleAsync(Fact(1,"Stale",company) with{EventId=Guid.NewGuid()});
  Check(db.Set<CostingPartReference>().Single(x=>x.GenerationId==next).Name=="Standby","same-version and stale guards stay strict");
  context.Current=context.Current with{CompanyId=company2};await handler.HandleAsync(Fact(2,"Other company",company2));
  Check(db.Set<CostingPartReference>().Count()==3&&db.Set<CostingReceipt>().Count(x=>x.EventId==eventId)==3,"same ID and receipt isolated by company");
  async Task Coexist<T>()where T:ProjectionEntity,new()
  {
   var id=Guid.NewGuid();foreach(var generation in new[]{old,next})foreach(var co in new[]{company,company2})db.Add(new T{Id=id,TenantId=tenant,CompanyId=co,GenerationId=generation});
   await db.SaveChangesAsync();Check(db.Set<T>().Count(x=>x.Id==id)==4,typeof(T).Name+" actual SQLite same-ID rows coexist across generations and companies");
  }
  await Coexist<CostingCatalogReference>();await Coexist<CostingRateReference>();await Coexist<ReleasedCostInput>();
  var types=new[]{typeof(CostingPartReference),typeof(CostingCatalogReference),typeof(CostingRateReference),typeof(ReleasedCostInput),typeof(CostingReceipt)};
  foreach(var type in types)Check(db.Model.FindEntityType(type)!.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"TenantId","CompanyId","GenerationId","Id"}),type.Name+" generation primary key");
  Check(db.Model.FindEntityType(typeof(CostingReceipt))!.GetIndexes().Single(x=>x.IsUnique).Properties.Select(x=>x.Name).SequenceEqual(new[]{"TenantId","CompanyId","GenerationId","Handler","EventId"}),"receipt uniqueness includes tenant company generation");
  Check(db.Model.FindEntityType(typeof(PartCostingPolicy))!.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"Id"}),"business policy primary key unchanged");
  foreach(var type in new[]{typeof(StandardCostVersion),typeof(InventoryCostLayer),typeof(InventoryValueSnapshot),typeof(CostAdjustmentType)})Check(db.Model.FindEntityType(type)!.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"Id"}),type.Name+" business primary key unchanged");
  var writes=store.WriteCount;context.Current=context.Current with{Kind=ProjectionExecutionKind.FrozenExport};
  try{await handler.HandleAsync(Fact(3,"Forbidden",company2) with{EventId=Guid.NewGuid()});throw new Exception("Expected read-only rejection");}catch(InvalidOperationException){}
  Check(store.WriteCount==writes,"read-only rejects before entering write transaction");
  context.Current=context.Current with{Kind=ProjectionExecutionKind.DerivedExportReconciliation};
  try{await handler.HandleAsync(Fact(3,"Forbidden derived",company2) with{EventId=Guid.NewGuid()});throw new Exception("Expected derived read-only rejection");}catch(InvalidOperationException){}
  Check(store.WriteCount==writes,"derived export also rejects incoming write before transaction");
  context.Current=context.Current with{Kind=ProjectionExecutionKind.StandbyReplay,CompanyId=company};
  var method=Guid.NewGuid();var release=new ManufacturingMethodReleasedV1{TenantId=tenant,CompanyId=company,Id=method,Version=3,PartId=part,BomSnapshotJson="{\"SnapshotJson\":\"{}\"}",OutputUomId=Guid.NewGuid(),OutputBaseQuantity=2,OutputToPartBaseFactor=1};
  await new CostingMethodObsoletedHandler(writer).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,Version=5,PartId=part});
  await new CostingMethodReleasedHandler(writer).HandleAsync(release);
  var input=db.Set<ReleasedCostInput>().Single(x=>x.Id==method);Check(input.ReleaseVersion==3&&input.EligibilityVersion==5&&input.Version==5&&!input.IsActive&&input.SnapshotJson==release.BomSnapshotJson,"late release fills frozen payload without reviving newer tombstone");
  await new CostingMethodReleasedHandler(writer).HandleAsync(release with{EventId=Guid.NewGuid(),BomSnapshotJson="mutated"});
  Check(input.SnapshotJson==release.BomSnapshotJson,"equal release clock does not overwrite immutable snapshot");
  await new CostingMethodObsoletedHandler(writer).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,Version=4,PartId=part});
  Check(input.EligibilityVersion==5,"stale eligibility does not overwrite tombstone clock");
  Check(input.OutputUomSourceVersion==0&&input.OutputUomRequiredVersion==0,"missing explicit output UOM evidence is not fabricated");
  var services=new ServiceCollection();services.AddInventoryCostingSetup();using var provider=services.BuildServiceProvider();var entries=provider.GetServices<ProjectionHandlerRegistration>().ToArray();
  Check(entries.Length==9&&entries.All(x=>x.Owner=="Inventory.Costing"&&x.Role==RebuildHandlerRole.Projection&&x.HandlerType.GetInterfaces().Any(i=>i.IsGenericType&&i.GetGenericTypeDefinition()==typeof(IIntegrationEventHandler<>)&&i.GetGenericArguments()[0]==x.EventType)),"registry contains nine actual upstream concrete projection handlers only");
  Check(services.Single(x=>x.ServiceType==typeof(IFrozenDerivedReferenceExporter)).ImplementationType==typeof(CostingDerivedReadinessExporter)&&!services.Any(x=>x.ServiceType==typeof(IProjectionGenerationVerifier)),"typed pure derived exporter and no self-digest verifier capability");
  context.Current=null;store.LiveGeneration=next;await handler.HandleAsync(Fact(3,"Promoted live",company) with{EventId=Guid.NewGuid()});
  Check(db.Set<CostingPartReference>().Single(x=>x.GenerationId==old).Name=="Live"&&db.Set<CostingPartReference>().Single(x=>x.GenerationId==next&&x.CompanyId==company).Name=="Promoted live","null context follows changed live pointer without touching retired generation");
  Check(store.PublishCount==publishes+2&&policy.ReadinessVersion==16,"normal live still invalidates business readiness and publishes");
  var liveMethod=Guid.NewGuid();await new CostingMethodObsoletedHandler(writer).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=liveMethod,Version=5,PartId=part});var livePublishes=store.PublishCount;
  await new CostingMethodReleasedHandler(writer).HandleAsync(release with{Id=liveMethod,EventId=Guid.NewGuid()});
  var liveInput=db.Set<ReleasedCostInput>().Single(x=>x.Id==liveMethod);Check(!liveInput.IsActive&&liveInput.SnapshotJson==""&&liveInput.Version==5&&store.PublishCount==livePublishes,"live stale release cannot mutate payload, revive tombstone or invalidate business");
 }
}
sealed class GenerationContext:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
sealed class GenerationOutbox{public Guid Id{get;set;}public string Body{get;set;}="";}
sealed class GenerationDb(DbContextOptions<GenerationDb> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder b)
 {
  b.AddInventoryCostingSetupEntities();new StandardCostVersionConfiguration().Configure(b.Entity<StandardCostVersion>());b.Entity<StandardCostVersion>().Ignore(x=>x.RowVersion);
  new InventoryCostLayerConfiguration().Configure(b.Entity<InventoryCostLayer>());b.Entity<InventoryCostLayer>().Ignore(x=>x.RowVersion);
  new InventoryValueSnapshotConfiguration().Configure(b.Entity<InventoryValueSnapshot>());b.Entity<InventoryValueSnapshot>().Ignore(x=>x.RowVersion);
  new CostAdjustmentTypeConfiguration().Configure(b.Entity<CostAdjustmentType>());b.Entity<CostAdjustmentType>().Ignore(x=>x.RowVersion);
  b.Entity<GenerationOutbox>().HasKey(x=>x.Id);
 }
}
sealed class GenerationStore(GenerationDb db,GenerationContext context,Guid live):IModuleStore<InventoryCostingModule>
{
 public Guid LiveGeneration{get;set;}=live;public int WriteCount{get;private set;}public int PublishCount{get;private set;}
 Guid Generation=>context.Current?.FixedGeneration==true?context.Current.GenerationId:LiveGeneration;
 public IQueryable<T> Query<T>()where T:class
 {
  if(typeof(T).Assembly!=typeof(InventoryCostingModule).Assembly)throw new InvalidOperationException("Foreign owner query");
  var query=db.Set<T>().AsQueryable();if(typeof(ProjectionEntity).IsAssignableFrom(typeof(T))){var generation=Generation;query=query.Where(x=>EF.Property<Guid>(x,"GenerationId")==generation);}return query;
 }
 public void Add<T>(T row)where T:class{if(row is ProjectionEntity projection)projection.GenerationId=Generation;db.Add(row);}
 public void Remove<T>(T row)where T:class=>db.Remove(row);
 public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){WriteCount++;await using var tx=await db.Database.BeginTransactionAsync(ct);try{var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}catch{await tx.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}}
 public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){PublishCount++;db.Add(new GenerationOutbox{Id=fact.EventId,Body=JsonSerializer.Serialize(fact,fact.GetType())});return Task.CompletedTask;}
 public async Task SaveChangesAsync(CancellationToken ct=default)=>await db.SaveChangesAsync(ct);
}
