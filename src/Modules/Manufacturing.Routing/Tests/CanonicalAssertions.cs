using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using OberstoneERP.Setup;

internal static class RoutingCanonicalAssertions
{
 public static async Task Run()
 {
  await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
  await using var db=new TestDb(new DbContextOptionsBuilder<TestDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
  var tenant=Guid.NewGuid();var generation=Guid.NewGuid();var companies=new[]{Guid.NewGuid(),Guid.NewGuid()};var stamp=new DateTimeOffset(2025,7,8,9,10,11,TimeSpan.Zero);
  var binding=new ProjectionDatasetBinding(Guid.NewGuid(),Guid.NewGuid(),tenant,generation,new string('A',64),30,"Manufacturing.Routing",new string('B',64),2);
  var dataset=new ProjectionFactDataset(binding,RoutingExpectedProjectionBuilder.Sources,20,17);var facts=new Facts();
  var part=new PartChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=Guid.NewGuid(),Version=3,PartNumber="PART",Name="Part",ItemType="Manufactured",ProductType="Stock",SetupStatus="Draft",LifecycleStatus="Active",BaseUomId=Guid.NewGuid(),RevisionControl="Required",SerialTracking="None",LotTracking="None",IsActive=true};
  var revision=new RevisionReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=Guid.NewGuid(),Version=3,PartId=part.Id,PartVersion=3,RevisionCode="A",Status="Approved",Specification="original",IsActive=true};
  var scope=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=companies[0],Version=3,Kind="Company",Code="CO",Name="Company",IsActive=true,CurrencyId=Guid.NewGuid()};
  var inventory=new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=Guid.Empty,Id=part.BaseUomId,Version=3,Kind="Uom",Code="EA",Name="Each",IsActive=true,DecimalPlaces=2,UomClass=0};
  var manufacturing=new ManufacturingReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=Guid.NewGuid(),Version=3,Kind="Resource",Code="RES",Name="Resource",IsActive=true,Capabilities=[new(Guid.NewGuid(),Guid.NewGuid(),1,0.9m,5)],DailyCapacity=8,UomId=inventory.Id};
  var supplier=new SupplierReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=Guid.NewGuid(),Version=3,Code="SUP",Name="Supplier",IsActive=true,IsDeleted=false,Status="Approved"};
  var service=new SupplierServiceReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[0],Id=Guid.NewGuid(),Version=3,Code="QUOTE",Name="Quote",IsActive=true,IsDeleted=false,Status="Approved",SupplierId=supplier.Id,ServiceType=SupplierServiceType.SubcontractOperation,CurrencyId=scope.CurrencyId!.Value,ServiceUomId=inventory.Id,UnitPrice=12.5m,EffectiveFrom=new(2025,1,1),EffectiveTo=new(2027,1,1)};
  facts.Add(part,"Part",0);facts.Add(revision,"Revision",0);facts.Add(scope,"Scope",0);facts.Add(inventory,"Inventory",0);facts.Add(manufacturing,"Manufacturing",0);facts.Add(supplier,"Supplier",0);facts.Add(service,"SupplierService",0);
  for(var i=0;i<205;i++)facts.Add(scope with{EventId=Guid.NewGuid(),CompanyId=companies[i%2],Id=Guid.NewGuid(),Kind="Site",Code=$"SITE{i:D3}",Name=$"Site {i}",IsActive=i%4!=0,IsDeleted=i%11==0,CurrencyId=null},"Scope",i+1);
  var derived=service with{EventId=Guid.NewGuid(),Status="Draft",IsActive=false};facts.Add(derived,"SupplierService",0,ProjectionFactOrigin.DerivedFrozen);
  var finalService=derived with{EventId=Guid.NewGuid(),Timestamp=stamp.AddHours(1),Version=4,UnitPrice=99,CurrencyId=Guid.NewGuid(),Status="Approved",IsActive=true};facts.Add(finalService,"SupplierService",21,ProjectionFactOrigin.PostFreezeDelta);
  facts.Add(part with{EventId=Guid.NewGuid(),Version=2,PartNumber="STALE"},"Part",22,ProjectionFactOrigin.PostFreezeDelta);
  var derivedManufacturing=manufacturing with{EventId=Guid.NewGuid(),IsActive=true,IsDeleted=true,Capabilities=[]};facts.Add(derivedManufacturing,"Manufacturing",0,ProjectionFactOrigin.DerivedFrozen);
  var builder=new RoutingExpectedProjectionBuilder(facts);var expected=await builder.BuildAsync(dataset);
  var context=new Context();var store=new TestStore(db);var writer=new RoutingReferenceWriter(store,context);
  async Task Apply<T>(FrozenProjectionFact<T> entry)where T:class,IIntegrationEvent
  {
   var fact=entry.Fact;var company=(Guid)typeof(T).GetProperty("CompanyId")!.GetValue(fact)!;var publisher=RoutingExpectedProjectionBuilder.Sources.Single(x=>x.SourceAlias==entry.SourceAlias).Publisher;
   context.Current=new("Manufacturing.Routing",tenant,company,generation,ProjectionExecutionKind.StandbyReplay,binding.OperationId,binding.ClaimNumber,false,entry.Origin==ProjectionFactOrigin.PostFreezeDelta?null:new(entry.SealId,publisher,entry.Position,fact.EventId,typeof(T).FullName!,entry.PayloadDigest,entry.Origin==ProjectionFactOrigin.AuthoritativeFrozen?ProjectionImportKind.AuthoritativeFrozen:ProjectionImportKind.DerivedReconciliation));
   switch(fact)
   {
    case PartChangedV1 m:await new RoutingPartHandler(writer).HandleAsync(m);break;case RevisionReferenceChangedV1 m:await new RoutingRevisionHandler(writer).HandleAsync(m);break;
    case ScopeReferenceChangedV1 m:await new RoutingScopeHandler(writer).HandleAsync(m);break;case InventoryReferenceChangedV1 m:await new RoutingInventoryHandler(writer).HandleAsync(m);break;
    case ManufacturingReferenceChangedV1 m:await new RoutingManufacturingHandler(writer).HandleAsync(m);break;case SupplierReferenceChangedV1 m:await new RoutingSupplierHandler(writer).HandleAsync(m);break;
    case SupplierServiceReferenceChangedV1 m:await new RoutingSupplierServiceHandler(writer).HandleAsync(m);break;default:throw new Exception("Unknown fixture contract");
   }
  }
  foreach(var entry in facts.Typed<PartChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<RevisionReferenceChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<ScopeReferenceChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<InventoryReferenceChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<ManufacturingReferenceChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<SupplierReferenceChangedV1>())await Apply(entry);foreach(var entry in facts.Typed<SupplierServiceReferenceChangedV1>())await Apply(entry);
  var business=new RoutingHeader{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[0],Code="BUSINESS",Name="Business",RoutingVersion="1",RoutingFamilyId=Guid.NewGuid(),Version=17};db.Add(business);
  db.Add(new RoutingReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[0],GenerationId=ProjectionGenerations.Legacy,Owner="Items",Kind="Part",SourceId=part.Id,SourceVersion=999,Version=999,Code="CORRUPTOLD",Json="{}",SourceTimestamp=stamp});await db.SaveChangesAsync();db.ChangeTracker.Clear();
  var actualStore=new ActualStore(db);var reader=new RoutingActualProjectionReader(actualStore,context);
  ProjectionExecutionScope ReadScope()=>new("Manufacturing.Routing",tenant,Guid.Empty,generation,ProjectionExecutionKind.DerivedExportReconciliation,binding.OperationId,binding.ClaimNumber,true);
  context.Current=ReadScope();var actual=await reader.ReadAsync(binding);int assertions=0;
  void Check(bool condition,string label){if(!condition)throw new Exception(label);assertions++;Console.WriteLine("PASS "+label);}
  async Task Reject(Func<Task> action,string label){try{await action();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Missing rejection: "+label);}
  Check(((IOwnerExpectedProjectionBuilder)builder).SourceContracts.SequenceEqual(RoutingExpectedProjectionBuilder.Sources),"Routing instance SPI exposes exact closed source manifest");
  Check(actual==expected&&actual.RowCount==212,"Routing independent seven-contract facts equal all seven real handlers across tenant companies and Company0");
  Check(actualStore.Queries==3&&actualStore.Writes==0,"Routing actual reader keysets >200 rows in three Take100 pages, reference-only readonly");
  Check(typeof(RoutingExpectedProjectionBuilder).GetConstructors().Single().GetParameters().Single().ParameterType==typeof(IFrozenProjectionFactReader),"Routing expected builder has no store/cache/handler dependency");
  var registrations=new ServiceCollection().AddRoutingSetup();Check(registrations.Any(x=>x.ServiceType==typeof(IOwnerExpectedProjectionBuilder)&&x.ImplementationType==typeof(RoutingExpectedProjectionBuilder))&&registrations.Any(x=>x.ServiceType==typeof(IOwnerActualProjectionReader)&&x.ImplementationType==typeof(RoutingActualProjectionReader)),"Routing canonical SPI services registered");
  Check(!registrations.Any(x=>x.ServiceType==typeof(IProjectionGenerationVerifier)||x.ServiceType==typeof(IProjectionProgressEvidenceReader)),"Routing does not fake verifier/progress capability");
  Check(await db.Set<RoutingHeader>().Where(x=>x.Id==business.Id).Select(x=>x.Version).SingleAsync()==17&&store.Events.Count==0,"Routing reference reconstruction/canonical reading never changes business versions or outgoing events");
  var serviceRow=await db.Set<RoutingReference>().AsNoTracking().SingleAsync(x=>x.GenerationId==generation&&x.SourceId==service.Id);var resourceRow=await db.Set<RoutingReference>().AsNoTracking().SingleAsync(x=>x.GenerationId==generation&&x.SourceId==manufacturing.Id);
  Check(serviceRow.SourceVersion==4&&JsonSerializer.Deserialize<SupplierServiceReferenceChangedV1>(serviceRow.Json)!.UnitPrice==99,"Routing exact original quote JSON/economics and highest source version retained");
  Check(!resourceRow.IsActive&&JsonSerializer.Deserialize<ManufacturingReferenceChangedV1>(resourceRow.Json)!.IsDeleted,"Routing derived retirement remains independent catalog tombstone, never rebuilds routing economics");
  async Task Different(string label){Check((await reader.ReadAsync(binding)).Digest!=expected.Digest&&await builder.BuildAsync(dataset)==expected,label+" detected while independent expected remains unchanged");}
  async Task Update(Func<IQueryable<RoutingReference>,Task<int>> update){await update(db.Set<RoutingReference>().Where(x=>x.Id==serviceRow.Id&&x.GenerationId==generation));}
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.SourceVersion,999L).SetProperty(x=>x.Version,999L)));await Different("Routing corrupt higher999 source version");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.SourceVersion,4L).SetProperty(x=>x.Version,4L).SetProperty(x=>x.Code,"BAD")));await Different("Routing corrupt code");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Code,serviceRow.Code).SetProperty(x=>x.Json,JsonSerializer.Serialize(finalService with{Status="Draft"}))));await Different("Routing corrupt quote status JSON");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Json,JsonSerializer.Serialize(finalService with{SupplierId=Guid.NewGuid()}))));await Different("Routing corrupt exact source pin JSON");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Json,JsonSerializer.Serialize(finalService with{UnitPrice=1000}))));await Different("Routing corrupt quote economics JSON");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Json,serviceRow.Json).SetProperty(x=>x.IsActive,false)));await Different("Routing corrupt availability");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.IsActive,true).SetProperty(x=>x.SourceTimestamp,stamp)));await Different("Routing corrupt genuine publisher source audit");
  await Update(q=>q.ExecuteUpdateAsync(x=>x.SetProperty(x=>x.SourceTimestamp,serviceRow.SourceTimestamp)));
  var siteRow=await db.Set<RoutingReference>().AsNoTracking().FirstAsync(x=>x.GenerationId==generation&&x.Kind=="Site");db.Remove(siteRow);await db.SaveChangesAsync();db.ChangeTracker.Clear();await Different("Routing dropped negative/scope identity");db.Add(siteRow);await db.SaveChangesAsync();db.ChangeTracker.Clear();
  var extra=new RoutingReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[0],GenerationId=generation,Owner="Items",Kind="Part",SourceId=Guid.NewGuid(),SourceVersion=3,Version=3,SourceTimestamp=stamp,Code="EXTRA",Name="Extra",IsActive=true,Json=JsonSerializer.Serialize(part)};db.Add(extra);await db.SaveChangesAsync();await Different("Routing extra foreign reference");db.Remove(extra);await db.SaveChangesAsync();db.ChangeTracker.Clear();
  await db.Set<RoutingReference>().Where(x=>x.GenerationId==generation&&x.SourceId==manufacturing.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.IsActive,true));await Different("Routing corrupted tombstone eligibility");await db.Set<RoutingReference>().Where(x=>x.GenerationId==generation&&x.SourceId==manufacturing.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.IsActive,false));
  Check(await reader.ReadAsync(binding)==expected,"Routing restoring semantics restores independent canonical match");
  await db.Set<RoutingReference>().Where(x=>x.GenerationId==generation).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.ObservedAt,stamp.AddYears(2)).SetProperty(x=>x.ModifiedAt,stamp.AddYears(2)).SetProperty(x=>x.CreatedAt,stamp.AddYears(2)).SetProperty(x=>x.EventId,Guid.NewGuid()));Check(await reader.ReadAsync(binding)==expected,"Routing excludes local clocks/actor/envelope bookkeeping from canonical digest");
  foreach(var invalid in new ProjectionExecutionScope?[]{null,ReadScope() with{Kind=ProjectionExecutionKind.StandbyReplay},ReadScope() with{AllCompanies=false},ReadScope() with{CompanyId=companies[0]},ReadScope() with{GenerationId=Guid.NewGuid()},ReadScope() with{Owner="Manufacturing.Foreign"},ReadScope() with{ClaimNumber=4},ReadScope() with{TenantId=Guid.NewGuid()},ReadScope() with{OperationId=Guid.NewGuid()}}){context.Current=invalid;await Reject(()=>reader.ReadAsync(binding),"Routing untrusted canonical read scope rejected");}context.Current=ReadScope();
  await Reject(()=>builder.BuildAsync(dataset with{Sources=RoutingExpectedProjectionBuilder.Sources.Select(x=>x with{Publisher="Foreign"}).ToArray()}),"Routing wrong source publisher binding rejected");
  await Reject(()=>builder.BuildAsync(dataset with{Sources=RoutingExpectedProjectionBuilder.Sources.Select(x=>x with{SourceAlias=x.SourceAlias.ToLowerInvariant()}).ToArray()}),"Routing wrong exact source alias rejected");
  var bad=facts.Copy();bad.Replace<PartChangedV1>(0,e=>e with{PayloadDigest=new string('0',64)});await Reject(()=>new RoutingExpectedProjectionBuilder(bad).BuildAsync(dataset),"Routing expected rejects unbound source payload hash");
  bad=facts.Copy();bad.Replace<PartChangedV1>(0,e=>e with{SealId=Guid.Empty});await Reject(()=>new RoutingExpectedProjectionBuilder(bad).BuildAsync(dataset),"Routing expected rejects missing source seal");
  bad=facts.Copy();bad.Replace<PartChangedV1>(0,e=>{var foreign=e.Fact with{TenantId=Guid.NewGuid()};return e with{Fact=foreign,PayloadDigest=Hash(foreign)};});await Reject(()=>new RoutingExpectedProjectionBuilder(bad).BuildAsync(dataset),"Routing expected rejects foreign tenant source identity");
  bad=facts.Copy();bad.Replace<SupplierServiceReferenceChangedV1>(2,e=>e with{Position=31});await Reject(()=>new RoutingExpectedProjectionBuilder(bad).BuildAsync(dataset),"Routing expected rejects delta beyond bounded head");
  bad=facts.Copy();bad.Add(part with{EventId=Guid.NewGuid(),PartNumber="CONFLICT"},"Part",23,ProjectionFactOrigin.PostFreezeDelta);await Reject(()=>new RoutingExpectedProjectionBuilder(bad).BuildAsync(dataset),"Routing unsealed equal-version delta cannot overwrite canonical source");
  using(var cancellation=new CancellationTokenSource()){cancellation.Cancel();try{await reader.ReadAsync(binding,cancellation.Token);throw new Exception("Missing cancellation");}catch(OperationCanceledException){Check(true,"Routing actual reader cancellation honored");}try{await builder.BuildAsync(dataset,cancellation.Token);throw new Exception("Missing cancellation");}catch(OperationCanceledException){Check(true,"Routing independent builder cancellation honored");}}
  Check(actualStore.Writes==0,"Routing canonical reader and negative probes never invoke a write API");Console.WriteLine($"Routing canonical SQLite: {assertions} assertions passed.");
 }
 private static string Hash<T>(T fact)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact)));
 private sealed class Context:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
 private sealed class Facts:IFrozenProjectionFactReader
 {
  private readonly Dictionary<Type,List<object>> entries=[];
  public void Add<T>(T fact,string alias,long position,ProjectionFactOrigin origin=ProjectionFactOrigin.AuthoritativeFrozen)where T:class{if(!entries.TryGetValue(typeof(T),out var rows))entries[typeof(T)]=rows=[];rows.Add(new FrozenProjectionFact<T>(fact,origin,position,alias,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid(),Hash(fact)));}
  public IEnumerable<FrozenProjectionFact<T>> Typed<T>()where T:class=>entries.GetValueOrDefault(typeof(T),[]).Cast<FrozenProjectionFact<T>>();
  public Facts Copy(){var copy=new Facts();foreach(var pair in entries)copy.entries[pair.Key]=[..pair.Value];return copy;}
  public void Replace<T>(int index,Func<FrozenProjectionFact<T>,FrozenProjectionFact<T>> replace)where T:class=>entries[typeof(T)][index]=replace((FrozenProjectionFact<T>)entries[typeof(T)][index]);
  public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[EnumeratorCancellation] CancellationToken ct=default)where T:class{foreach(var entry in Typed<T>()){ct.ThrowIfCancellationRequested();yield return entry;}await Task.CompletedTask;}
 }
 private sealed class ActualStore(TestDb db):IModuleStore<RoutingModule>
 {
  public int Queries{get;private set;}public int Writes{get;private set;}
  public IQueryable<T> Query<T>()where T:class{if(typeof(T)!=typeof(RoutingReference))throw new Exception("Nonreference query");Queries++;return db.Set<T>();}
  public void Add<T>(T row)where T:class{Writes++;throw new Exception("Readonly");}public void Remove<T>(T row)where T:class{Writes++;throw new Exception("Readonly");}public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;throw new Exception("Readonly");}public Task SaveChangesAsync(CancellationToken ct=default){Writes++;throw new Exception("Readonly");}public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){Writes++;throw new Exception("Readonly");}
 }
}
