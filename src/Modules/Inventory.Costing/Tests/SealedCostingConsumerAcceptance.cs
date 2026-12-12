using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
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

static class SealedCostingConsumerAcceptance
{
 [ModuleInitializer]public static void Initialize()=>Run().GetAwaiter().GetResult();
 static void Check(bool value,string name){if(!value)throw new Exception("FAILED sealed costing: "+name);Console.WriteLine("PASS sealed costing: "+name);}
 static async Task Reject(Func<Task> action,string name){try{await action();throw new Exception("Expected rejection "+name);}catch(InvalidOperationException){Check(true,name);}}
 sealed record Scenario(string Name,Guid Company,Func<long,bool,IIntegrationEvent> Fact,Func<IIntegrationEvent,Task> Handle,Func<ProjectionEntity> Row,Func<bool> Canonical);
 static async Task Run()
 {
  using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();using var db=new GenerationDb(new DbContextOptionsBuilder<GenerationDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
  var tenant=Guid.NewGuid();var company=Guid.NewGuid();var generation=Guid.NewGuid();var live=Guid.NewGuid();var operation=Guid.NewGuid();var part=Guid.NewGuid();var wrongPart=Guid.NewGuid();var uom=Guid.NewGuid();var currency=Guid.NewGuid();var wrongCurrency=Guid.NewGuid();var site=Guid.NewGuid();var wrongSite=Guid.NewGuid();var bomId=Guid.NewGuid();var family=Guid.NewGuid();var routeId=Guid.NewGuid();var revision=Guid.NewGuid();var methodId=Guid.NewGuid();var obsoleteId=Guid.NewGuid();var currencyId=Guid.NewGuid();var warehouse=Guid.NewGuid();var rateId=Guid.NewGuid();var target=Guid.NewGuid();var date=new DateOnly(2026,1,1);
  var policy=new PartCostingPolicy{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,PartId=part,Version=7,ReadinessVersion=19};var cost=new StandardCostVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,VersionCode="KEEP",MaterialCost=12,TotalCost=12,PolicyVersion=7,PartSourceVersion=5,Status=CostVersionStatus.Approved};var layer=new InventoryCostLayer{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,RemainingQuantity=4,OriginalQuantity=5,RemainingCost=48,UnitCost=12};var valuation=new InventoryValueSnapshot{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,QuantityOnHand=4,TotalValue=48,UnitCost=12};db.AddRange(policy,cost,layer,valuation);await db.SaveChangesAsync();
  var context=new GenerationContext();var store=new GenerationStore(db,context,generation);var writer=new CostingReferenceWriter(store,context);
  ProjectionExecutionScope Scope(Guid co)=>new("Inventory.Costing",tenant,co,generation,ProjectionExecutionKind.StandbyReplay,operation,17);
  ProjectionExecutionScope Seal(IIntegrationEvent fact,Guid co,ProjectionImportKind kind=ProjectionImportKind.AuthoritativeFrozen)
  {
   var type=fact.GetType();var owner=type.Assembly.GetName().Name!;if(owner.EndsWith(".Contracts"))owner=owner[..^10];
   var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact,type)));
   return Scope(co) with{Import=new(Guid.NewGuid(),owner,0,fact.EventId,type.FullName!,hash,kind)};
  }
  BomSnapshotV1 Bom(Guid id,bool canonical)=>new(id,family,part,null,null,canonical?"CANONICAL":"OLD","A",date,null,2,uom,1,"Manufacturing",[]);
  BomVersionReleasedV1 BomFact(Guid id,long version,bool canonical)=>new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=version,BomFamilyId=family,PartId=part,VersionLabel="A",EffectiveFrom=date,SnapshotJson=JsonSerializer.Serialize(Bom(id,canonical)),SourceVersions=[new("Part",part,5),new("Uom",uom,2)]};
  RoutingVersionReleasedV1 Route(long version,bool canonical)=>new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=routeId,Version=version,RoutingFamilyId=family,Code="ROUTE",RoutingVersion="A",PartId=part,RevisionId=revision,SiteId=site,EffectiveFrom=date,MinimumLotSize=1,MaximumLotSize=100,SnapshotJson=JsonSerializer.Serialize(new{SchemaVersion=1,Routing=new{Id=routeId,Version=version,Values=new{PartId=part,Code=canonical?"CANONICAL":"OLD"}},Operations=Array.Empty<object>()}),SourceEvidence=[]};
  ManufacturingMethodReleasedV1 Method(long version,bool canonical)=>new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=methodId,Version=version,MethodId=methodId,PartId=part,PartSourceVersion=5,BomVersionId=bomId,BomSourceVersion=3,OutputUomId=uom,OutputBaseQuantity=2,OutputToPartBaseFactor=1,EffectiveFrom=date,BomSnapshotJson=JsonSerializer.Serialize(BomFact(bomId,3,canonical)),Evidence=[new("Uom",uom,2,2,new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero))]};
  T Row<T>(Guid id,Guid co)where T:ProjectionEntity=>db.Set<T>().Single(x=>x.Id==id&&x.CompanyId==co&&x.GenerationId==generation);
  var scenarios=new[]{
   new Scenario("Part",company,(v,c)=>new PartChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=part,Version=v,PartNumber="P",Name=c?"CANONICAL":"OLD",ItemType="Purchased",ProductType="Stock",SetupStatus="Active",LifecycleStatus="Active",BaseUomId=uom,RevisionControl="None",SerialTracking="None",LotTracking="None"},m=>new CostingPartHandler(writer).HandleAsync((PartChangedV1)m),()=>Row<CostingPartReference>(part,company),()=>Row<CostingPartReference>(part,company).Name=="CANONICAL"),
   new Scenario("Scope",company,(v,c)=>new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=company,Version=v,Kind="Company",Code="CO",Name="Company",IsActive=true,CurrencyId=c?currency:wrongCurrency},m=>new CostingScopeHandler(writer).HandleAsync((ScopeReferenceChangedV1)m),()=>Row<CostingCatalogReference>(company,company),()=>Row<CostingCatalogReference>(company,company).CurrencyId==currency),
   new Scenario("Bootstrap",Guid.Empty,(v,c)=>new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=currencyId,Version=v,Kind="Currency",Code="USD",Name="Currency",IsActive=c},m=>new CostingBootstrapHandler(writer).HandleAsync((BootstrapReferenceChangedV1)m),()=>Row<CostingCatalogReference>(currencyId,Guid.Empty),()=>Row<CostingCatalogReference>(currencyId,Guid.Empty).IsActive),
   new Scenario("Inventory",company,(v,c)=>new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=warehouse,Version=v,Kind="Warehouse",Code="WH",Name="Warehouse",IsActive=true,SiteId=c?site:wrongSite},m=>new CostingInventoryReferenceHandler(writer).HandleAsync((InventoryReferenceChangedV1)m),()=>Row<CostingCatalogReference>(warehouse,company),()=>Row<CostingCatalogReference>(warehouse,company).ParentId==site),
   new Scenario("BOM",company,(v,c)=>BomFact(bomId,v,c),m=>new CostingBomReleasedHandler(writer).HandleAsync((BomVersionReleasedV1)m),()=>Row<ReleasedCostInput>(bomId,company),()=>Row<ReleasedCostInput>(bomId,company).SnapshotJson.Contains("CANONICAL")),
   new Scenario("Routing",company,(v,c)=>Route(v,c),m=>new CostingRoutingReleasedHandler(writer).HandleAsync((RoutingVersionReleasedV1)m),()=>Row<ReleasedCostInput>(routeId,company),()=>Row<ReleasedCostInput>(routeId,company).SnapshotJson.Contains("CANONICAL")),
   new Scenario("Method release",company,(v,c)=>Method(v,c),m=>new CostingMethodReleasedHandler(writer).HandleAsync((ManufacturingMethodReleasedV1)m),()=>Row<ReleasedCostInput>(methodId,company),()=>Row<ReleasedCostInput>(methodId,company).SnapshotJson.Contains("CANONICAL")),
   new Scenario("Method obsolete",company,(v,c)=>new ManufacturingMethodObsoletedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=obsoleteId,Version=v,PartId=c?part:wrongPart},m=>new CostingMethodObsoletedHandler(writer).HandleAsync((ManufacturingMethodObsoletedV1)m),()=>Row<ReleasedCostInput>(obsoleteId,company),()=>Row<ReleasedCostInput>(obsoleteId,company).PartId==part),
   new Scenario("Rate",company,(v,c)=>new ManufacturingCostRateChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=rateId,Version=v,TargetKind="Resource",TargetId=target,RateKind="Labor",CurrencyId=currency,AmountPerHour=c?2:1,EffectiveFrom=date,Status="Approved",IsActive=true},m=>new CostingRateHandler(writer).HandleAsync((ManufacturingCostRateChangedV1)m),()=>Row<CostingRateReference>(rateId,company),()=>Row<CostingRateReference>(rateId,company).AmountPerHour==2)
  };
  string Business()=>JsonSerializer.Serialize(new{policy=db.Set<PartCostingPolicy>().Single(),cost=db.Set<StandardCostVersion>().Single(),layer=db.Set<InventoryCostLayer>().Single(),valuation=db.Set<InventoryValueSnapshot>().Single(),outbox=db.Set<GenerationOutbox>().ToList()});var business=Business();
  foreach(var scenario in scenarios)
  {
   context.Current=Scope(scenario.Company);await scenario.Handle(scenario.Fact(5,false));Check(!scenario.Canonical(),scenario.Name+" initial shadow row materialized");
   var equal=scenario.Fact(5,true);await scenario.Handle(equal);Check(!scenario.Canonical(),scenario.Name+" normal standby equal version remains strict");
   var pristine=scenario.Fact(6,true);var node=JsonNode.Parse(JsonSerializer.Serialize(pristine,pristine.GetType()))!;node["Timestamp"]=pristine.Timestamp.AddHours(1);var tampered=(IIntegrationEvent)node.Deserialize(pristine.GetType())!;context.Current=Seal(pristine,scenario.Company);var writes=store.WriteCount;var receipts=db.Set<CostingReceipt>().Count();await Reject(()=>scenario.Handle(tampered),scenario.Name+" actual-message payload tamper rejects even a higher incoming version");Check(!scenario.Canonical()&&store.WriteCount==writes&&db.Set<CostingReceipt>().Count()==receipts,scenario.Name+" tamper cannot poison row or receipt before transaction");
   var canonical=scenario.Fact(5,true);context.Current=Seal(canonical,scenario.Company);await scenario.Handle(canonical);Check(scenario.Canonical()&&scenario.Row().Version==5,scenario.Name+" AUTH sealed equal version replaces canonical projection");
   receipts=db.Set<CostingReceipt>().Count();var modified=scenario.Row().ModifiedAt;await scenario.Handle(canonical);Check(db.Set<CostingReceipt>().Count()==receipts&&scenario.Row().ModifiedAt==modified,scenario.Name+" sealed event durable replay remains deduplicated");
   var derived=scenario.Fact(5,false);context.Current=Seal(derived,scenario.Company,ProjectionImportKind.DerivedReconciliation);await scenario.Handle(derived);Check(!scenario.Canonical()&&scenario.Row().Version==5,scenario.Name+" DERIVED sealed equal version binds original canonical event");
   canonical=scenario.Fact(5,true);context.Current=Seal(canonical,scenario.Company);await scenario.Handle(canonical);
   var stale=scenario.Fact(4,false);context.Current=Seal(stale,scenario.Company);await scenario.Handle(stale);Check(scenario.Canonical()&&scenario.Row().Version==5,scenario.Name+" sealed stale facet never replaces newer source");
   var liveEqual=scenario.Fact(5,false);context.Current=Seal(liveEqual,scenario.Company) with{Kind=ProjectionExecutionKind.CurrentEvent};await scenario.Handle(liveEqual);Check(scenario.Canonical()&&scenario.Row().Version==5,scenario.Name+" live equal guard remains strict even with provenance fields");
   Check(Business()==business&&store.PublishCount==0,scenario.Name+" shadow correction leaves business readiness, approval economics, quantities and outbox unchanged");
  }
  var partFact=scenarios[0].Fact(5,false);
  foreach(var change in new Func<ProjectionExecutionScope,ProjectionExecutionScope>[]
  {
   s=>s with{Import=s.Import! with{ContractName="Wrong.Contract"}},s=>s with{Import=s.Import! with{FactEventId=Guid.NewGuid()}},s=>s with{Import=s.Import! with{SourceOwner="Foreign.Owner"}},s=>s with{ClaimNumber=0},s=>s with{Import=s.Import! with{ExportId=Guid.Empty}},s=>s with{AllCompanies=true},s=>s with{OperationId=Guid.Empty}
  })
  {context.Current=change(Seal(partFact,company));var writes=store.WriteCount;await Reject(()=>scenarios[0].Handle(partFact),"shared seal rejects mismatched contract/event/publisher/claim/export/all-company/operation binding");Check(store.WriteCount==writes&&scenarios[0].Canonical(),"invalid seal cannot write before transaction");}
  var method=Method(5,true);var invalidMethod=method with{PartSourceVersion=0};context.Current=Seal(invalidMethod,company);var before=db.Set<CostingReceipt>().Count();await Reject(()=>new CostingMethodReleasedHandler(writer).HandleAsync(invalidMethod),"valid seal cannot import fabricated nonpositive method source pin");Check(db.Set<CostingReceipt>().Count()==before&&scenarios[6].Canonical(),"invalid immutable method pin rolls back projection and receipt");
  invalidMethod=method with{OutputBaseQuantity=3};context.Current=Seal(invalidMethod,company);await Reject(()=>new CostingMethodReleasedHandler(writer).HandleAsync(invalidMethod),"valid seal cannot weaken exact immutable BOM output quantum");
  invalidMethod=method with{Evidence=[]};context.Current=Seal(invalidMethod,company);await Reject(()=>new CostingMethodReleasedHandler(writer).HandleAsync(invalidMethod),"valid seal cannot fabricate missing positive exact output-UOM evidence");
  invalidMethod=method with{BomSnapshotJson=JsonSerializer.Serialize(BomFact(bomId,4,true))};context.Current=Seal(invalidMethod,company);await Reject(()=>new CostingMethodReleasedHandler(writer).HandleAsync(invalidMethod),"valid seal cannot rewrite nested publisher envelope source version pin");
  var invalidBom=BomFact(bomId,5,true) with{SnapshotJson=JsonSerializer.Serialize(Bom(Guid.NewGuid(),true))};context.Current=Seal(invalidBom,company);await Reject(()=>new CostingBomReleasedHandler(writer).HandleAsync(invalidBom),"valid seal cannot replace released BOM with another immutable source identity");
  context.Current=Scope(company);await new CostingMethodObsoletedHandler(writer).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=methodId,Version=8,PartId=part});
  var retired=Method(5,false);context.Current=Seal(retired,company);await new CostingMethodReleasedHandler(writer).HandleAsync(retired);var row=Row<ReleasedCostInput>(methodId,company);Check(row.ReleaseVersion==5&&row.EligibilityVersion==8&&row.Version==8&&!row.IsActive&&!row.SnapshotJson.Contains("CANONICAL"),"equal canonical release correction preserves newer eligibility tombstone and aggregate clock");
  var staleRelease=Method(4,true);context.Current=Seal(staleRelease,company);await new CostingMethodReleasedHandler(writer).HandleAsync(staleRelease);Check(!row.IsActive&&row.ReleaseVersion==5&&row.EligibilityVersion==8&&!row.SnapshotJson.Contains("CANONICAL"),"older sealed release facet cannot overwrite retired immutable payload");
  var staleEligibility=new ManufacturingMethodObsoletedV1{TenantId=tenant,CompanyId=company,Id=methodId,Version=7,PartId=wrongPart};context.Current=Seal(staleEligibility,company);await new CostingMethodObsoletedHandler(writer).HandleAsync(staleEligibility);Check(row.PartId==part&&row.EligibilityVersion==8&&!row.IsActive,"older sealed eligibility facet cannot rewrite newer retirement");
  Check(Business()==business&&store.PublishCount==0&&db.Set<GenerationOutbox>().Count()==0,"all nine sealed handlers and rejected immutable payloads retain all business/version/economics/outbox boundaries");
 }
}
