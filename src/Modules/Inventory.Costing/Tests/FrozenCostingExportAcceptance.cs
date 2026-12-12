using System.Runtime.CompilerServices;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Entities;

static class FrozenCostingExportAcceptance
{
 [ModuleInitializer]public static void Initialize()=>Run().GetAwaiter().GetResult();
 static void Check(bool value,string name){if(!value)throw new Exception("FAILED frozen costing: "+name);Console.WriteLine("PASS frozen costing: "+name);}
 static async Task Reject(Func<Task> action,string name){try{await action();throw new Exception("Expected rejection: "+name);}catch(InvalidOperationException){Check(true,name);}}
 static async Task Run()
 {
  using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();using var db=new GenerationDb(new DbContextOptionsBuilder<GenerationDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
  var tenant=Guid.NewGuid();var otherTenant=Guid.NewGuid();var company=Guid.NewGuid();var company2=Guid.NewGuid();var part=Guid.NewGuid();var currency=Guid.NewGuid();var uom=Guid.NewGuid();var actor=Guid.NewGuid();var live=Guid.NewGuid();var next=Guid.NewGuid();var operation=Guid.NewGuid();var export=Guid.NewGuid();var audit=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);var from=new DateOnly(2026,1,1);var until=new DateOnly(2027,1,1);
  PartCostingPolicy Policy(Guid co,string method,string status="Approved")=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=co,PartId=part,Version=3,ReadinessVersion=20,PartSourceVersion=1,Mode="Override",CostingMethod=method,CurrencyId=currency,EffectiveFrom=from,EffectiveTo=until,Status=status,IsActive=status!="Archived",CreatedAt=audit,CreatedBy=actor,ApprovedBy=status=="Approved"?actor:null,ApprovedAt=status=="Approved"?audit:null};
  var policy=Policy(company,"StandardCosting");var second=Policy(company2,"FIFO");var archived=Policy(company2,"FIFO","Archived");var outsider=Policy(company,"FIFO");outsider.TenantId=otherTenant;db.AddRange(policy,second,archived,outsider);
  for(var i=0;i<103;i++){var draft=Policy(i%2==0?company:company2,"FIFO","Draft");draft.PartId=Guid.NewGuid();db.Add(draft);}
  var inherited=Policy(company,"StandardCosting");inherited.Mode="Inherit";inherited.SiteId=Guid.NewGuid();inherited.CurrencyId=Guid.Empty;db.Add(inherited);
  var cost=new StandardCostVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,PolicyId=policy.Id,PolicyVersion=policy.Version,PartSourceVersion=1,Version=6,VersionCode="IMMUTABLE",CurrencyId=currency,BaseUomId=uom,Status=CostVersionStatus.Approved,VersionType=CostVersionType.Current,IsActive=true,MaterialCost=3,LaborCost=2,OverheadCost=1,SubcontractCost=4,TotalCost=10,EffectiveDate=from.ToDateTime(TimeOnly.MinValue),ExpirationDate=until.ToDateTime(TimeOnly.MinValue),CreatedBy=actor,CreatedAt=audit.UtcDateTime,ApprovedBy=actor,ApprovedAt=audit.UtcDateTime};db.Add(cost);
  var adjustment=new CostAdjustmentType{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=7,Code="LIVE",Name="Live",Direction=AdjustmentDirection.Increase,IsActive=true,CreatedAt=audit.UtcDateTime,CreatedBy=actor,DefaultOffsetAccountId=Guid.NewGuid()};
  var deleted=new CostAdjustmentType{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company2,Version=9,Code="DELETED",Name="Deleted",Direction=AdjustmentDirection.Decrease,IsActive=false,IsDeleted=true,CreatedAt=audit.UtcDateTime,CreatedBy=actor,ModifiedAt=audit.UtcDateTime.AddDays(1),ModifiedBy=actor,DeletedAt=audit.UtcDateTime.AddDays(1),DeletedBy=actor,ArchiveReason="retained tombstone"};db.AddRange(adjustment,deleted);
  db.Add(new InventoryCostLayer{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,RemainingQuantity=5,OriginalQuantity=6,UnitCost=10,RemainingCost=50});db.Add(new InventoryValueSnapshot{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=part,QuantityOnHand=5,UnitCost=10,TotalValue=50});
  foreach(var generation in new[]{live,next})
  {
   db.Add(new CostingPartReference{Id=part,TenantId=tenant,CompanyId=company,GenerationId=generation,Version=generation==live?1:2,CostingIdentityVersion=1,SetupStatus="Active",LifecycleStatus="Active",BaseUomId=uom,ObservedAt=audit});
   db.Add(new CostingCatalogReference{Id=company,TenantId=tenant,CompanyId=company,GenerationId=generation,Version=4,Kind="Company",CurrencyId=currency,ObservedAt=audit});
   db.Add(new CostingCatalogReference{Id=currency,TenantId=tenant,CompanyId=Guid.Empty,GenerationId=generation,Version=3,Kind="Currency",ObservedAt=audit});
   db.Add(new CostingCatalogReference{Id=uom,TenantId=tenant,CompanyId=Guid.Empty,GenerationId=generation,Version=8,Kind="Uom",IsActive=generation==live,ObservedAt=audit});
   db.Add(new CostingCatalogReference{Id=inherited.SiteId!.Value,TenantId=tenant,CompanyId=company,GenerationId=generation,Version=1,Kind="Site",ParentId=company,ObservedAt=audit});
  }
  await db.SaveChangesAsync();
  var context=new GenerationContext{Current=new("Inventory.Costing",tenant,Guid.Empty,live,ProjectionExecutionKind.FrozenExport,operation,12,true)};var store=new GenerationStore(db,context,live);var source=new CostingSourceExporter(store,context);var derived=new CostingDerivedReadinessExporter(store,context);
  var request=new FrozenExportRequest(operation,export,tenant,"Inventory.Costing",live,12,1);
  string Snapshot()=>JsonSerializer.Serialize(new{policies=db.Set<PartCostingPolicy>().OrderBy(x=>x.Id).ToList(),costs=db.Set<StandardCostVersion>().OrderBy(x=>x.Id).ToList(),adjustments=db.Set<CostAdjustmentType>().OrderBy(x=>x.Id).ToList(),layers=db.Set<InventoryCostLayer>().ToList(),values=db.Set<InventoryValueSnapshot>().ToList(),refs=db.Set<CostingCatalogReference>().OrderBy(x=>x.GenerationId).ThenBy(x=>x.Id).ToList(),parts=db.Set<CostingPartReference>().OrderBy(x=>x.GenerationId).ToList(),outbox=db.Set<GenerationOutbox>().ToList()});
  var baseline=Snapshot();var writer=new CaptureCostingFacts();await source.ExportAsync(request,writer,default);
  Check(source.ContractTypes.SequenceEqual(new[]{typeof(CostingPolicyChangedV1),typeof(CostAdjustmentTypeChangedV1)})&&derived.ContractTypes.SequenceEqual(new[]{typeof(CostReadinessChangedV1)}),"closed publisher-owned source and typed derived contract whitelists");
  var dependencies=((IFrozenDerivedReferenceExporter)derived).ReadDependencies;
  Check(dependencies.SequenceEqual(new[]
  {
   new FrozenProjectionReadDependency("Inventory.Items",typeof(OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Inventory.Common",typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen)
  })&&dependencies is IList<FrozenProjectionReadDependency> {IsReadOnly:true},"derived dependency instance SPI is exact readonly minimal four authoritative foreign query inputs, no manufactured/rate/readiness dependencies");
  Check(writer.Facts.Count==109&&writer.Facts.All(x=>x.Fact is not CostReadinessChangedV1),"one-row GUID keyset crosses 100 rows and never exports cached readiness or fabricated approved-cost contracts");
  Check(writer.Facts.Select(x=>x.Key).Distinct().Count()==writer.Facts.Count&&writer.Facts.All(x=>x.Fact is CostingSnapshotV1 s?s.TenantId==tenant:((CostAdjustmentTypeChangedV1)x.Fact).TenantId==tenant),"tenant-only keyset excludes outsider and has stable unique source keys");
  Check(writer.Facts.OfType<object>().Count()>0&&writer.Facts.Count(x=>x.Fact is CostingPolicyChangedV1 p&&p.CompanyId==company2)>0&&writer.Facts.Any(x=>x.Fact is CostAdjustmentTypeChangedV1 a&&a.CompanyId==company2&&a.IsDeleted&&!a.IsActive),"all-company source export retains inactive and deleted tombstones");
  var sourcePolicy=(CostingPolicyChangedV1)writer.Facts.Single(x=>x.Fact is CostingPolicyChangedV1 p&&p.Id==policy.Id).Fact;
  Check(sourcePolicy.Version==20&&sourcePolicy.PolicyVersion==3&&sourcePolicy.PartSourceVersion==1&&sourcePolicy.Timestamp==audit,"policy source uses actual stored readiness clock, master version, own source pin and UTC audit");
  var sourceInherited=(CostingPolicyChangedV1)writer.Facts.Single(x=>x.Fact is CostingPolicyChangedV1 p&&p.Id==inherited.Id).Fact;Check(sourceInherited.CurrencyId==currency&&sourceInherited.CostingMethod=="StandardCosting","authoritative inheritance resolves own policy masters without foreign reference/cache reads");
  var deletedFact=(CostAdjustmentTypeChangedV1)writer.Facts.Single(x=>x.Fact is CostAdjustmentTypeChangedV1 a&&a.Id==deleted.Id).Fact;Check(deletedFact.Version==9&&deletedFact.Timestamp==new DateTimeOffset(audit.UtcDateTime.AddDays(1))&&!JsonSerializer.Serialize(deletedFact).Contains("OffsetAccount"),"adjustment tombstone preserves real version/audit without publishing GL authority");
  var secondWriter=new CaptureCostingFacts();await source.ExportAsync(request with{ChunkSize=100},secondWriter,default);Check(JsonSerializer.Serialize(writer.Facts.Select(x=>new{x.Key,x.Version,Payload=JsonSerializer.Serialize(x.Fact,x.Fact.GetType())}))==JsonSerializer.Serialize(secondWriter.Facts.Select(x=>new{x.Key,x.Version,Payload=JsonSerializer.Serialize(x.Fact,x.Fact.GetType())})), "1 and 100 row source pages produce identical deterministic facts");
  Check(Snapshot()==baseline&&store.WriteCount==0&&store.PublishCount==0,"authoritative export is read-only with immutable approved buckets, business versions, stock and outbox");
  await Reject(()=>source.ExportAsync(request with{ChunkSize=0},new CaptureCostingFacts(),default),"zero chunk rejected");await Reject(()=>source.ExportAsync(request with{ChunkSize=101},new CaptureCostingFacts(),default),"over-100 chunk rejected");await Reject(()=>source.ExportAsync(request with{TenantId=otherTenant},new CaptureCostingFacts(),default),"request tenant cannot override trusted tenant");await Reject(()=>source.ExportAsync(request with{ClaimNumber=13},new CaptureCostingFacts(),default),"request cannot override trusted claim");
  context.Current=context.Current with{AllCompanies=false};await Reject(()=>source.ExportAsync(request,new CaptureCostingFacts(),default),"request cannot grant all-companies scope");context.Current=context.Current with{AllCompanies=true};
  using(var cancel=new CancellationTokenSource()){cancel.Cancel();try{await source.ExportAsync(request,new CaptureCostingFacts(),cancel.Token);throw new Exception("Expected cancellation");}catch(OperationCanceledException){Check(true,"source cancellation honored before reads/facts");}}
  context.Current=context.Current with{Kind=ProjectionExecutionKind.DerivedExportReconciliation,GenerationId=next};var derivedRequest=request with{GenerationId=next};var result=new CaptureCostingFacts();await derived.ExportAsync(derivedRequest,result,default);
  CostReadinessChangedV1 Readiness(CaptureCostingFacts capture,Guid id)=>(CostReadinessChangedV1)capture.Facts.Single(x=>((CostReadinessChangedV1)x.Fact).Id==id).Fact;
  var blocked=Readiness(result,policy.Id);Check(!blocked.IsReady&&blocked.Issues.Contains("InactiveReference")&&blocked.PartSourceVersion==2&&blocked.StandardCostSourceVersion==6,"derived NEW-epoch inactive UOM blocks despite ready LIVE refs while preserving approved cost evidence");
  Check(result.Facts.Count==107&&result.Facts.All(x=>x.Fact is CostReadinessChangedV1)&&Readiness(result,archived.Id) is{IsActive:false,IsReady:false},"derived keyset includes every own policy and emits typed negative readiness for tombstones");
  Check(blocked.Version==20&&policy.ReadinessVersion==20&&blocked.Timestamp==audit&&Snapshot()==baseline&&store.WriteCount==0&&store.PublishCount==0,"derived recomputation does not increment stored source clock or mutate approved economics, references, counters or outbox");
  var shadowUom=db.Set<CostingCatalogReference>().Single(x=>x.GenerationId==next&&x.Id==uom);shadowUom.IsActive=true;await db.SaveChangesAsync();var changedBaseline=Snapshot();result=new CaptureCostingFacts();await derived.ExportAsync(derivedRequest,result,default);var ready=Readiness(result,policy.Id);
  Check(ready.IsReady&&ready.PartSourceVersion==2&&ready.StandardCostVersionId==cost.Id&&ready.StandardCostSourceVersion==6&&ready.EffectiveTo==until,"pure NEW-epoch readiness recomputes Ready from own approved policy/cost plus NEW refs without rewriting frozen buckets");
  Check(Readiness(result,inherited.Id).IsReady&&Readiness(result,inherited.Id).CurrencyId==currency&&Readiness(result,inherited.Id).StandardCostVersionId==cost.Id,"derived inheritance uses exact approved parent policy/version and frozen cost evidence");
  Check(!Readiness(result,second.Id).IsReady,"wrong-company or absent company/part projections cannot borrow ready foreign references");
  Check(Snapshot()==changedBaseline&&cost.SubcontractCost==4&&cost.LaborCost==2,"derived does not recompute hourly buckets or subcontract FX and remains side-effect-free");
  cost.MaterialCost=99;await db.SaveChangesAsync();result=new CaptureCostingFacts();await derived.ExportAsync(derivedRequest,result,default);Check(!Readiness(result,policy.Id).IsReady&&Readiness(result,policy.Id).Issues.Contains("InvalidCost"),"inconsistent frozen approved economics are rejected, not silently recalculated");cost.MaterialCost=3;await db.SaveChangesAsync();
  context.Current=context.Current with{Kind=ProjectionExecutionKind.FrozenExport};await Reject(()=>derived.ExportAsync(derivedRequest,new CaptureCostingFacts(),default),"derived export cannot run against ordinary live/source export scope");context.Current=context.Current with{Kind=ProjectionExecutionKind.DerivedExportReconciliation};await Reject(()=>derived.ExportAsync(derivedRequest with{GenerationId=live},new CaptureCostingFacts(),default),"derived request cannot override fixed NEW generation");
  var savedVersion=policy.ReadinessVersion;policy.ReadinessVersion=0;await db.SaveChangesAsync();await Reject(()=>derived.ExportAsync(derivedRequest,new CaptureCostingFacts(),default),"nonpositive genuine stored source clock rejected without invented version");policy.ReadinessVersion=savedVersion;await db.SaveChangesAsync();
  context.Current=context.Current with{Kind=ProjectionExecutionKind.FrozenExport,GenerationId=live};adjustment.CreatedAt=default;await db.SaveChangesAsync();await Reject(()=>source.ExportAsync(request,new CaptureCostingFacts(),default),"missing stored source audit rejected without fabricated current timestamp");
  var services=new ServiceCollection();services.AddSingleton<IModuleStore<InventoryCostingModule>>(store);services.AddSingleton<IProjectionExecutionContext>(context);services.AddInventoryCostingSetup();using var provider=services.BuildServiceProvider();using var serviceScope=provider.CreateScope();Check(serviceScope.ServiceProvider.GetServices<IFrozenReferenceExporter>().Single() is CostingSourceExporter&&serviceScope.ServiceProvider.GetServices<IFrozenDerivedReferenceExporter>().Single() is CostingDerivedReadinessExporter,"DI keeps authoritative exporter separate from typed derived exporter without request identity dependencies");
 }
}
sealed class CaptureCostingFacts:IFrozenReferenceWriter
{
 public List<(IIntegrationEvent Fact,string Key,long Version)> Facts{get;}=[];
 public Task WriteAsync(IIntegrationEvent fact,string stableSourceKey,long sourceVersion,CancellationToken ct){ct.ThrowIfCancellationRequested();if(sourceVersion<=0)throw new Exception("Invalid source version");Facts.Add((fact,stableSourceKey,sourceVersion));return Task.CompletedTask;}
}
