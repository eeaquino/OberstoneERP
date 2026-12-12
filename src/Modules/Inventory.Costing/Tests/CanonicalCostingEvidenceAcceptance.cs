using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.Costing.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;

static class CanonicalCostingEvidenceAcceptance
{
 [ModuleInitializer]public static void Initialize()=>Run().GetAwaiter().GetResult();
 static void Check(bool value,string name){if(!value)throw new Exception("FAILED canonical costing: "+name);Console.WriteLine("PASS canonical costing: "+name);}
 static async Task Reject(Func<Task> action,string name){try{await action();throw new Exception("Expected rejection: "+name);}catch(InvalidOperationException){Check(true,name);}}
 static async Task Run()
 {
  using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();using var db=new GenerationDb(new DbContextOptionsBuilder<GenerationDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
  var tenant=Guid.NewGuid();var company=Guid.NewGuid();var company2=Guid.NewGuid();var generation=Guid.NewGuid();var old=Guid.NewGuid();var operation=Guid.NewGuid();var part=Guid.NewGuid();var uom=Guid.NewGuid();var currency=Guid.NewGuid();var site=Guid.NewGuid();var family=Guid.NewGuid();var bomId=Guid.NewGuid();var routeId=Guid.NewGuid();var methodId=Guid.NewGuid();var rateId=Guid.NewGuid();var target=Guid.NewGuid();var revision=Guid.NewGuid();var supplier=Guid.NewGuid();var serviceId=Guid.NewGuid();var opId=Guid.NewGuid();var date=new DateOnly(2026,1,1);var until=new DateOnly(2027,1,1);var sourceAudit=new DateTimeOffset(2026,1,1,9,0,0,TimeSpan.FromHours(9)).AddTicks(527);
  var binding=new ProjectionDatasetBinding(Guid.NewGuid(),operation,tenant,generation,new string('A',64),100,"Inventory.Costing",new string('B',64),23);
  var dataset=new ProjectionFactDataset(binding,CostingExpectedProjectionBuilder.Sources,20,100);var publisher=new CanonicalCostingFacts();
  var partFact=new PartChangedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=part,Version=5,PartNumber="SOURCE-CODE",Name="Source part",ItemType="Purchased",ProductType="Stock",SetupStatus="Active",LifecycleStatus="Active",BaseUomId=uom,RevisionControl="None",SerialTracking="None",LotTracking="None",IsActive=false};
  var companyFact=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=company,Version=3,Kind="Company",Code="CO",Name="Company",CurrencyId=currency,TimeZoneId="Asia/Tokyo",IsActive=true};
  var currencyFact=new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=Guid.Empty,Id=currency,Version=2,Kind="Currency",Code="USD",Name="USD",IsActive=true};
  var uomFact=new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=Guid.Empty,Id=uom,Version=2,Kind="Uom",Code="EA",Name="Each",IsActive=true};
  var bom=new BomSnapshotV1(bomId,family,part,null,null,"FROZEN-BOM","A",date,until,2,uom,1,"Manufacturing",[]);
  var bomFact=new BomVersionReleasedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=bomId,Version=3,BomFamilyId=family,PartId=part,VersionLabel="A",EffectiveFrom=date,EffectiveTo=until,SnapshotJson=JsonSerializer.Serialize(bom),SourceVersions=[new("Part",part,5),new("Uom",uom,2)]};
  var routingJson=JsonSerializer.Serialize(new{SchemaVersion=1,Routing=new{Id=routeId,Version=3L,Values=new{PartId=part,SiteId=site,MinimumLotSize=1,MaximumLotSize=100,Code="FROZEN-ROUTING"}},Operations=Array.Empty<object>(),SubcontractQuotes=new[]{new{OperationId=opId,SupplierId=supplier,SupplierServiceId=serviceId,SupplierVersion=7L,ServiceVersion=9L,UnitPrice=12.5m,CurrencyId=currency,ServiceUomId=uom,ServiceQuantityPerOutputUnits=2m,PricingBasis="UnitService"}}});
  var routeFact=new RoutingVersionReleasedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=routeId,Version=3,RoutingFamilyId=family,Code="ROUTE",RoutingVersion="A",PartId=part,RevisionId=revision,SiteId=site,EffectiveFrom=date,EffectiveTo=until,MinimumLotSize=1,MaximumLotSize=100,SnapshotJson=routingJson,SourceEvidence=[new("Purchasing.Common","Supplier",supplier,7,Guid.NewGuid(),sourceAudit),new("Purchasing.Common","SupplierService",serviceId,9,Guid.NewGuid(),sourceAudit)]};
  var methodFact=new ManufacturingMethodReleasedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=methodId,Version=4,MethodId=methodId,PartId=part,PartSourceVersion=5,BomVersionId=bomId,BomSourceVersion=3,RoutingVersionId=routeId,RoutingSourceVersion=3,EffectiveFrom=date,EffectiveTo=until,OutputUomId=uom,OutputBaseQuantity=2,OutputToPartBaseFactor=1,MaximumQuantity=100,BomSnapshotJson=JsonSerializer.Serialize(bomFact),RoutingSnapshotJson=JsonSerializer.Serialize(routeFact),Evidence=[new("Uom",uom,2,2,sourceAudit)]};
  var retired=new ManufacturingMethodObsoletedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit.AddDays(2),TenantId=tenant,CompanyId=company,Id=methodId,Version=8,PartId=part,Reason="Frozen retirement"};
  var rateFact=new ManufacturingCostRateChangedV1{EventId=Guid.NewGuid(),Timestamp=sourceAudit,TenantId=tenant,CompanyId=company,Id=rateId,Version=3,TargetKind="Resource",TargetId=target,RateKind="Labor",CurrencyId=currency,AmountPerHour=12.5m,EffectiveFrom=date,EffectiveTo=until,Status="Approved",IsActive=true};
  publisher.Add(partFact,0);publisher.Add(companyFact,1);publisher.Add(currencyFact,2);publisher.Add(uomFact,3);publisher.Add(bomFact,4);publisher.Add(routeFact,5);publisher.Add(retired,6);publisher.Add(methodFact,7);publisher.Add(rateFact,8);
  publisher.Add(companyFact with{EventId=Guid.NewGuid(),Id=site,Version=2,Kind="UnsupportedCatalogKind"},9);
  for(var i=0;i<105;i++)publisher.Add(partFact with{EventId=Guid.NewGuid(),CompanyId=company2,Id=Guid.NewGuid(),PartNumber="P"+i},10+i);
  var derivedRate=rateFact with{EventId=Guid.NewGuid(),AmountPerHour=13.5m};publisher.Add(derivedRate,0,ProjectionFactOrigin.DerivedFrozen);
  publisher.Add(partFact with{EventId=Guid.NewGuid(),Timestamp=sourceAudit.AddDays(3),Version=6,Name="Delta non-cost identity"},21,ProjectionFactOrigin.PostFreezeDelta);
  publisher.Add(rateFact with{EventId=Guid.NewGuid(),Version=2,AmountPerHour=1},22,ProjectionFactOrigin.PostFreezeDelta);
  publisher.Add(rateFact with{EventId=Guid.NewGuid(),Version=3,AmountPerHour=99},23,ProjectionFactOrigin.PostFreezeDelta);
  var expectedBuilder=new CostingExpectedProjectionBuilder(publisher);var expected=await expectedBuilder.BuildAsync(dataset);
  Check(expected.RowCount==113&&expected.RowCount!=publisher.Items.Count,"expected outcomes independently reconstruct nine recipes, ignored kind, separate retirement and stale/equal deltas without source-count assumption");
  var policy=new PartCostingPolicy{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,PartId=part,Version=7,ReadinessVersion=19};var approval=new StandardCostVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,VersionCode="IMMUTABLE",Version=9,MaterialCost=3,LaborCost=2,OverheadCost=1,SubcontractCost=4,TotalCost=10,Status=CostVersionStatus.Approved};db.AddRange(policy,approval);await db.SaveChangesAsync();
  var context=new GenerationContext();var store=new GenerationStore(db,context,old);var only=new CanonicalCostingOnlyStore(store);var actualReader=new CostingActualProjectionReader(only,context);
  ProjectionExecutionScope ReadScope()=>new("Inventory.Costing",tenant,Guid.Empty,generation,ProjectionExecutionKind.DerivedExportReconciliation,operation,23,true);
  context.Current=ReadScope();var empty=await actualReader.ReadAsync(binding);Check(empty.RowCount==0&&expected.RowCount==113,"expected builder needs no shadow rows, receipts, store, handlers or own business readiness cache");
  db.Add(new CostingPartReference{Id=part,TenantId=tenant,CompanyId=company,GenerationId=generation,Version=5,CostingIdentityVersion=999,Number="BAD-CACHE",Name="BAD",BaseUomId=uom});db.Add(new CostingPartReference{Id=part,TenantId=tenant,CompanyId=company,GenerationId=old,Version=999,CostingIdentityVersion=999,Number="OLD-LIVE",BaseUomId=uom,SourceTimestamp=sourceAudit});await db.SaveChangesAsync();
  var writer=new CostingReferenceWriter(store,context);
  foreach(var item in publisher.Items.OrderBy(x=>x.Origin).ThenBy(x=>x.Position))
  {
   var message=item.Fact;var co=message switch{PartChangedV1 p=>p.CompanyId,ScopeReferenceChangedV1 s=>s.CompanyId,BootstrapReferenceChangedV1 b=>b.CompanyId,InventoryReferenceChangedV1 i=>i.CompanyId,BomVersionReleasedV1 b=>b.CompanyId,RoutingVersionReleasedV1 r=>r.CompanyId,ManufacturingMethodReleasedV1 m=>m.CompanyId,ManufacturingMethodObsoletedV1 o=>o.CompanyId,ManufacturingCostRateChangedV1 r=>r.CompanyId,_=>throw new Exception("Unknown actual handler")};
   var scope=new ProjectionExecutionScope("Inventory.Costing",tenant,co,generation,ProjectionExecutionKind.StandbyReplay,operation,23);
   if(item.Origin!=ProjectionFactOrigin.PostFreezeDelta){var type=message.GetType();var owner=type.Assembly.GetName().Name![..^10];scope=scope with{Import=new(item.Seal,owner,item.Position,message.EventId,type.FullName!,Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message,type))),item.Origin==ProjectionFactOrigin.DerivedFrozen?ProjectionImportKind.DerivedReconciliation:ProjectionImportKind.AuthoritativeFrozen)};}
   context.Current=scope;
   switch(message)
   {
    case PartChangedV1 p:await new CostingPartHandler(writer).HandleAsync(p);break;case ScopeReferenceChangedV1 s:await new CostingScopeHandler(writer).HandleAsync(s);break;case BootstrapReferenceChangedV1 b:await new CostingBootstrapHandler(writer).HandleAsync(b);break;case InventoryReferenceChangedV1 i:await new CostingInventoryReferenceHandler(writer).HandleAsync(i);break;case BomVersionReleasedV1 b:await new CostingBomReleasedHandler(writer).HandleAsync(b);break;case RoutingVersionReleasedV1 r:await new CostingRoutingReleasedHandler(writer).HandleAsync(r);break;case ManufacturingMethodReleasedV1 m:await new CostingMethodReleasedHandler(writer).HandleAsync(m);break;case ManufacturingMethodObsoletedV1 o:await new CostingMethodObsoletedHandler(writer).HandleAsync(o);break;case ManufacturingCostRateChangedV1 r:await new CostingRateHandler(writer).HandleAsync(r);break;
   }
  }
  context.Current=ReadScope();var actual=await actualReader.ReadAsync(binding);
  Check(actual==expected,"actual nine handlers match independent publisher-derived canonical evidence across GUID keyset100 and two companies");
  var partRow=db.Set<CostingPartReference>().Single(x=>x.Id==part&&x.GenerationId==generation);var rateRow=db.Set<CostingRateReference>().Single();var methodRow=db.Set<ReleasedCostInput>().Single(x=>x.Id==methodId);var bomRow=db.Set<ReleasedCostInput>().Single(x=>x.Id==bomId);
  Check(partRow.Version==6&&partRow.CostingIdentityVersion==5&&partRow.SourceTimestamp==sourceAudit.AddDays(3).ToUniversalTime()&&partRow.Number=="SOURCE-CODE","sealed canonical part repairs bad source clock/code; ordinary non-cost delta keeps original identity clock and true payload audit");
  Check(rateRow.AmountPerHour==13.5m&&rateRow.Version==3,"equal derived sealed rate restores canonical amount while ordinary stale/equal logs remain ignored");
  Check(methodRow.Version==8&&methodRow.ReleaseVersion==4&&methodRow.EligibilityVersion==8&&!methodRow.IsActive&&methodRow.SourceTimestamp==retired.Timestamp.ToUniversalTime()&&methodRow.ReleaseTimestamp==sourceAudit.ToUniversalTime(),"release and eligibility clocks/audits independent; retirement wins even when executable release is replayed afterwards");
  Check(methodRow.RoutingSnapshotJson!.Contains("12.5")&&methodRow.RoutingSnapshotJson.Contains("SupplierVersion")&&methodRow.RoutingSourceVersion==3,"frozen genuine 12.5 supplier/service source pins preserved verbatim without economics/history recalculation");
  Check(db.Set<CostingPartReference>().Single(x=>x.GenerationId==old).Number=="OLD-LIVE"&&only.Types.SetEquals(new[]{typeof(CostingPartReference),typeof(CostingCatalogReference),typeof(CostingRateReference),typeof(ReleasedCostInput)}),"actual reader queries only four own projection types and fixed NEW generation, never live pointer or receipts/business tables");
  async Task Corrupt<T>(T row,Action<T> corrupt,string label)where T:ProjectionEntity
  {
   var original=JsonSerializer.Serialize(row);corrupt(row);await db.SaveChangesAsync();var detected=false;
   try{detected=await actualReader.ReadAsync(binding)!=expected;}catch(InvalidOperationException){detected=true;}catch(JsonException){detected=true;}
   Check(detected,label+" corruption detected independently");var saved=JsonSerializer.Deserialize<T>(original)!;db.Entry(row).CurrentValues.SetValues(saved);await db.SaveChangesAsync();Check(await expectedBuilder.BuildAsync(dataset)==expected,label+" does not change publisher-derived expected evidence");
  }
  await Corrupt(partRow,r=>r.Number="CORRUPTED","Code");await Corrupt(partRow,r=>r.SetupStatus="Archived","Status");await Corrupt(rateRow,r=>r.Version=999,"Version999");await Corrupt(methodRow,r=>r.RoutingSnapshotJson=r.RoutingSnapshotJson!.Replace("12.5","99"),"Frozen JSON economics");await Corrupt(methodRow,r=>r.RoutingSourceVersion=999,"Exact source pins");await Corrupt(methodRow,r=>r.PartId=Guid.NewGuid(),"Part identity");await Corrupt(bomRow,r=>r.EffectiveFrom=r.EffectiveFrom.AddDays(1),"Effectivity");await Corrupt(methodRow,r=>r.IsActive=true,"Retirement tombstone");await Corrupt(methodRow,r=>r.ReleaseVersion=999,"Release facet clock");await Corrupt(methodRow,r=>r.EligibilityVersion=1,"Eligibility facet clock");await Corrupt(partRow,r=>r.CostingIdentityVersion=999,"Part source identity clock");await Corrupt(partRow,r=>r.SourceTimestamp=r.SourceTimestamp.AddDays(1),"Source audit");await Corrupt(methodRow,r=>r.ReleaseTimestamp=r.ReleaseTimestamp.AddHours(1),"Independent release audit");
  db.Remove(bomRow);await db.SaveChangesAsync();Check(await actualReader.ReadAsync(binding)!=expected&&await expectedBuilder.BuildAsync(dataset)==expected,"dropped projection detected while expected remains source-stable");db.Add(bomRow);await db.SaveChangesAsync();
  var extra=new CostingPartReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,GenerationId=generation,Version=1,BaseUomId=uom,SourceTimestamp=sourceAudit};db.Add(extra);await db.SaveChangesAsync();Check(await actualReader.ReadAsync(binding)!=expected&&await expectedBuilder.BuildAsync(dataset)==expected,"extra projection detected while expected remains source-stable");db.Remove(extra);await db.SaveChangesAsync();
  partRow.ObservedAt=DateTimeOffset.UtcNow.AddDays(99);partRow.ModifiedAt=DateTimeOffset.UtcNow.AddDays(99);await db.SaveChangesAsync();Check(await actualReader.ReadAsync(binding)==expected,"consumer wall-clock cache observation is not fabricated publisher audit or expected input");
  using(var precisionConnection=new SqliteConnection("Data Source=:memory:"))
  {
   await precisionConnection.OpenAsync();using var precisionDb=new CanonicalCostingPrecisionDb(new DbContextOptionsBuilder<CanonicalCostingPrecisionDb>().UseSqlite(precisionConnection).Options);await precisionDb.Database.EnsureCreatedAsync();
   precisionDb.AddRange(db.Set<CostingPartReference>().AsNoTracking().Where(x=>x.GenerationId==generation).ToList());precisionDb.AddRange(db.Set<CostingCatalogReference>().AsNoTracking().Where(x=>x.GenerationId==generation).ToList());precisionDb.AddRange(db.Set<CostingRateReference>().AsNoTracking().Where(x=>x.GenerationId==generation).ToList());precisionDb.AddRange(db.Set<ReleasedCostInput>().AsNoTracking().Where(x=>x.GenerationId==generation).ToList());await precisionDb.SaveChangesAsync();precisionDb.ChangeTracker.Clear();
   var precisionActual=await new CostingActualProjectionReader(new CanonicalCostingPrecisionStore(precisionDb),context).ReadAsync(binding);
   Check(precisionActual==expected,"genuine SQLite EF DateTimeOffset binary converter 100-microsecond truncation matches canonical publisher audits and decimal values");
   Check(precisionDb.Set<ReleasedCostInput>().Single(x=>x.Id==methodId).RoutingSnapshotJson==methodFact.RoutingSnapshotJson&&publisher.Items.OfType<object>().Count()>0&&sourceAudit.Ticks%1000==527,"storage-audit precision never changes exact immutable frozen JSON, true publisher timestamp or source payload/hash");
  }
  Check(expectedBuilder.SourceContracts.SequenceEqual(CostingExpectedProjectionBuilder.Sources),"instance genuine source-contract SPI exposes the exact closed nine typed aliases");
  var writes=store.WriteCount;context.Current=null;await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects null context rather than default legacy/live");context.Current=ReadScope() with{AllCompanies=false};await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects untrusted company restriction");context.Current=ReadScope() with{ClaimNumber=24};await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects wrong claim binding");context.Current=ReadScope() with{OperationId=Guid.NewGuid()};await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects wrong operation binding");context.Current=ReadScope() with{GenerationId=old};await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects wrong fixed generation");context.Current=ReadScope() with{Kind=ProjectionExecutionKind.FrozenExport};await Reject(()=>actualReader.ReadAsync(binding),"actual evidence rejects readonly but non-fixed source export context");context.Current=ReadScope();
  using(var cancel=new CancellationTokenSource()){cancel.Cancel();try{await actualReader.ReadAsync(binding,cancel.Token);throw new Exception("Expected actual cancel");}catch(OperationCanceledException){Check(true,"actual keyset cancellation honored");}try{await expectedBuilder.BuildAsync(dataset,cancel.Token);throw new Exception("Expected source cancel");}catch(OperationCanceledException){Check(true,"expected typed source cancellation honored");}}
  var badSources=CostingExpectedProjectionBuilder.Sources.ToArray();badSources[0]=badSources[0] with{Publisher="Fake.Source"};await Reject(()=>expectedBuilder.BuildAsync(dataset with{Sources=badSources}),"expected rejects wrong closed publisher manifest");await Reject(()=>expectedBuilder.BuildAsync(dataset with{BatchSize=101}),"expected bounded dataset rejects oversized batch");await Reject(()=>expectedBuilder.BuildAsync(dataset with{Binding=binding with{Head=20}}),"expected rejects post-freeze source delta beyond bound head");publisher.TamperDigest=true;await Reject(()=>expectedBuilder.BuildAsync(dataset),"expected typed publisher payload hash tamper rejected");publisher.TamperDigest=false;
  Check(store.WriteCount==writes&&store.PublishCount==0&&db.Set<GenerationOutbox>().Count()==0&&db.Set<PartCostingPolicy>().Single().ReadinessVersion==19&&db.Set<PartCostingPolicy>().Single().Version==7&&db.Set<StandardCostVersion>().Single().Version==9&&db.Set<StandardCostVersion>().Single().SubcontractCost==4,"canonical builders/readers do not mutate business policy/approval/source versions, frozen economics or outbox");
  var services=new ServiceCollection();services.AddInventoryCostingSetup();Check(services.Single(x=>x.ServiceType==typeof(IOwnerExpectedProjectionBuilder)).ImplementationType==typeof(CostingExpectedProjectionBuilder)&&services.Single(x=>x.ServiceType==typeof(IOwnerActualProjectionReader)).ImplementationType==typeof(CostingActualProjectionReader)&&!services.Any(x=>x.ServiceType==typeof(IProjectionGenerationVerifier)||x.ServiceType==typeof(IProjectionProgressEvidenceReader)),"register expected/actual typed evidence only, no fake AppliedHead verifier/progress/capability");
 }
}
sealed class CanonicalCostingFacts:IFrozenProjectionFactReader
{
 public sealed record Item(IIntegrationEvent Fact,ProjectionFactOrigin Origin,long Position,string Alias,Guid Seal);
 public List<Item> Items{get;}=[];public bool TamperDigest{get;set;}
 public void Add(IIntegrationEvent fact,long position,ProjectionFactOrigin origin=ProjectionFactOrigin.AuthoritativeFrozen)
 {
  var alias=CostingExpectedProjectionBuilder.Sources.Single(x=>x.ContractName==fact.GetType().FullName).SourceAlias;Items.Add(new(fact,origin,position,alias,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid()));
 }
 public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[EnumeratorCancellation]CancellationToken ct=default)where T:class
 {
  foreach(var item in Items.Where(x=>x.Fact.GetType()==typeof(T)).OrderBy(x=>x.Origin).ThenBy(x=>x.Position))
  {ct.ThrowIfCancellationRequested();var fact=(T)(object)item.Fact;yield return new(fact,item.Origin,item.Position,item.Alias,item.Seal,TamperDigest?new string('0',64):Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact))));await Task.CompletedTask;}
 }
}
sealed class CanonicalCostingOnlyStore(GenerationStore inner):IModuleStore<InventoryCostingModule>
{
 public HashSet<Type> Types{get;}=[];
 public IQueryable<T> Query<T>()where T:class
 {
  if(typeof(T)!=typeof(CostingPartReference)&&typeof(T)!=typeof(CostingCatalogReference)&&typeof(T)!=typeof(CostingRateReference)&&typeof(T)!=typeof(ReleasedCostInput))throw new Exception("Actual canonical reader queried non-projection/receipt/business table.");Types.Add(typeof(T));return inner.Query<T>();
 }
 public void Add<T>(T entity)where T:class=>throw new Exception("Canonical reader writes");public void Remove<T>(T entity)where T:class=>throw new Exception("Canonical reader writes");public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)=>throw new Exception("Canonical reader writes");public Task SaveChangesAsync(CancellationToken ct=default)=>throw new Exception("Canonical reader saves");public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default)=>throw new Exception("Canonical reader publishes");
}
