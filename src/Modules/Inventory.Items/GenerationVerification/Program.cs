using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

var checks=0;
void Check(bool value,string message){if(!value)throw new Exception(message);checks++;Console.WriteLine("PASS "+message);}
using var connection=new SqliteConnection("Data Source=:memory:");connection.Open();
using var db=new ItemsDb(new DbContextOptionsBuilder<ItemsDb>().UseSqlite(connection).Options);db.Database.EnsureCreated();
foreach(var type in new[]{typeof(ItemReference),typeof(ItemMethodReference)})
{
 var model=db.Model.FindEntityType(type)!;
 Check(model.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"TenantId","CompanyId","GenerationId","Id"}),type.Name+" canonical epoch PK");
 Check((Guid)model.FindProperty("GenerationId")!.GetDefaultValue()! == ProjectionGenerations.Legacy&&ProjectionGenerations.Legacy!=Guid.Empty,type.Name+" positive legacy SQL default");
 Check(((ProjectionEntity)Activator.CreateInstance(type)!).GenerationId==ProjectionGenerations.Legacy,type.Name+" deterministic CLR initial legacy");
 Check(model.GetIndexes().Where(x=>x.IsUnique).All(x=>new[]{"TenantId","CompanyId","GenerationId"}.All(n=>x.Properties.Any(p=>p.Name==n))),type.Name+" unique indexes generation qualified");
}
foreach(var type in new[]{typeof(Item),typeof(ItemRevision),typeof(ItemGroup),typeof(ProductFamily),typeof(RevisionTransition),typeof(ItemActivationOperation),typeof(ItemActivationAttempt),typeof(ItemActivationSelectionGuard),typeof(ItemRevisionChangeExecution)})
{
 var model=db.Model.FindEntityType(type)!;Check(model.FindProperty("GenerationId")==null,type.Name+" business/history not converted");
 Check(model.FindPrimaryKey()!.Properties.Select(p=>p.Name).SequenceEqual(new[]{"Id"}),type.Name+" original business PK");
}
var tenant=Guid.NewGuid();var company=Guid.NewGuid();var otherCompany=Guid.NewGuid();var epoch=Guid.NewGuid();var id=Guid.NewGuid();var context=new Execution();var store=new Store(db);
var historic=new ItemRevision{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,ItemId=Guid.NewGuid(),RevisionCode="A",ChangeDescription="captured-original",Version=17};var group=new ItemGroup{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Code="G",Name="Group"};db.Add(group);db.Add(new Item{Id=historic.ItemId,TenantId=tenant,CompanyId=company,ItemGroupId=group.Id,BaseUomId=Guid.NewGuid(),ItemNumber="P",Name="Owned",Version=19});db.Add(historic);
var operation=new ItemActivationOperation{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,PartId=historic.ItemId,Status="WaitingForReferences",Version=11};db.Add(operation);db.SaveChanges();
var fact=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Kind="Site",Code="S",Name="Old",Version=8,IsActive=false,IsDeleted=true};
await new ItemsScopeReferenceHandler(store).HandleAsync(fact);
context.Current=new("Inventory.Items",tenant,company,epoch,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1);
await new ItemsScopeReferenceHandler(store,context).HandleAsync(fact with{Version=2,Name="New"});
context.Current=context.Current with{CompanyId=otherCompany};
await new ItemsScopeReferenceHandler(store,context).HandleAsync(fact with{CompanyId=otherCompany,Version=1,Name="Other"});
Check(db.Set<ItemReference>().Count(x=>x.Id==id)==3,"same real source ID coexists across old/new epochs and companies");
Check(db.Set<ItemReference>().Single(x=>x.Id==id&&x.GenerationId==ProjectionGenerations.Legacy).SourceVersion==8,"new epoch leaves old clock untouched");
context.Current=context.Current with{CompanyId=company};
await new ItemsScopeReferenceHandler(store,context).HandleAsync(fact with{Version=1,IsDeleted=false,IsActive=true});
Check(!db.Set<ItemReference>().Single(x=>x.Id==id&&x.GenerationId==epoch&&x.CompanyId==company).IsActive,"standby stale event never resurrects tombstone");
await new ItemsBootstrapReferenceHandler(store,context).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=tenant,Id=Guid.NewGuid(),Kind="Currency",Code="USD",Name="Dollar",Version=1,IsActive=true});
await new ItemsInventoryReferenceHandler(store,context).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Kind="Uom",Code="EA",Name="Each",Version=1,IsActive=true});
await new ItemsAccountingReadinessHandler(store,context).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=1,EffectiveDate=new(2030,1,1)});
await new ItemsCostReadinessHandler(store,context).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),PartId=historic.ItemId,Version=1,PartSourceVersion=19,PolicyId=Guid.NewGuid(),PolicyVersion=1,CostingMethod="AverageCosting",CurrencyId=Guid.NewGuid()});
var method=Guid.NewGuid();
var released=new ManufacturingMethodReleasedV1{TenantId=tenant,CompanyId=company,Id=method,PartId=historic.ItemId,MethodId=Guid.NewGuid(),Version=1,Code="M"};
await new ItemsMethodReleasedHandler(store).HandleAsync(released);
await new ItemsMethodReadinessHandler(store,context).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,PartId=historic.ItemId,Version=12,IsReady=true});
await new ItemsMethodReleasedHandler(store,context).HandleAsync(released);
await new ItemsMethodRetiredHandler(store,context).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,PartId=historic.ItemId,Version=3});
await new ItemsMethodReadinessHandler(store,context).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,PartId=historic.ItemId,Version=13,IsReady=true});
var result=db.Set<ItemMethodReference>().Single(x=>x.Id==method&&x.GenerationId==epoch);
Check(result.ReleaseSourceVersion==1&&result.ReadinessSourceVersion==13&&result.RetirementSourceVersion==3,"method facet clocks stay independent in new epoch");
Check(result.IsRetired&&!result.IsActive&&result.HasReleasedSnapshot,"retirement survives later readiness and preserves release snapshot");
Check(db.Set<ItemMethodReference>().Single(x=>x.Id==method&&x.GenerationId==ProjectionGenerations.Legacy).ReadinessSourceVersion==0,"old method generation remains unchanged");
Check(historic.Version==17&&historic.ChangeDescription=="captured-original","historical owned specification never rewritten");
Check(operation.Version==11&&operation.Status=="WaitingForReferences"&&db.Set<ItemActivationAttempt>().Count()==0&&db.Set<ItemRevisionChangeExecution>().Count()==0,"pure replay advances no activation/saga/command receipts");
Check(store.Outgoing==0,"all eight standby handlers publish nothing");
var writes=store.Writes;context.Current=context.Current with{Kind=ProjectionExecutionKind.FrozenExport};
try{await new ItemsScopeReferenceHandler(store,context).HandleAsync(fact with{Version=99});throw new Exception("Read-only accepted");}catch(InvalidOperationException){Check(store.Writes==writes,"read-only rejects before entering any write");}
try{await new ItemsMethodReadinessHandler(store,context).HandleAsync(new(){TenantId=tenant,CompanyId=company,Id=method,PartId=historic.ItemId,Version=99});throw new Exception("Read-only accepted");}catch(InvalidOperationException){Check(store.Writes==writes,"read-only method effect rejects before write");}
using var provider=new ServiceCollection().AddInventoryItemsSetup().BuildServiceProvider();var registrations=provider.GetServices<ProjectionHandlerRegistration>().ToArray();
Check(registrations.Length==8&&registrations.All(x=>x.Owner=="Inventory.Items"&&x.Role==RebuildHandlerRole.Projection),"exact eight concrete projection-role registrations");
Check(registrations.All(x=>x.HandlerType!=typeof(ItemsEngineeringChangeRequestHandler)),"typed ECO command handler excluded");
await EqualityVerification.Run(db,store,tenant,company,epoch,Check);
db.Add(new ProductFamily{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Code="F",Name="Family",Version=4,CreatedAt=new DateTimeOffset(2030,1,1,0,0,0,TimeSpan.Zero),ModifiedAt=new DateTimeOffset(2030,1,1,0,0,0,TimeSpan.Zero)});
var secondGroup=new ItemGroup{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=otherCompany,Code="G2",Name="Other group",Version=3};db.Add(secondGroup);
db.Add(new Item{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=otherCompany,ItemGroupId=secondGroup.Id,ItemNumber="OTHER",Name="Other company",BaseUomId=Guid.NewGuid(),Version=7,IsDeleted=true});db.SaveChanges();
foreach(var entry in db.ChangeTracker.Entries<OberstoneERP.Modules.Finance.Common.Entities.BaseEntity>())entry.Entity.CreatedAt=new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc);db.SaveChanges();
var exporter=new InventoryItemsFrozenReferenceExporter(store);var capture=new Capture();
var request=new FrozenExportRequest(Guid.NewGuid(),Guid.NewGuid(),tenant,"Inventory.Items",epoch,1,1);
store.ExportOnly=true;writes=store.Writes;await exporter.ExportAsync(request,capture,default);
Check(capture.Facts.Count==6,"bounded GUID keyset exports all four actual master types across companies");
Check(capture.Facts.OfType<OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1>().Any(x=>x.CompanyId==otherCompany&&!x.IsActive),"authoritative deleted part emitted as inactive tombstone");
var revisionFact=capture.Facts.OfType<OberstoneERP.Modules.Inventory.Items.Contracts.RevisionReferenceChangedV1>().Single();
Check(revisionFact.Specification=="captured-original"&&revisionFact.PartVersion==19,"source export retains exact captured specification and parent source version");
Check(capture.Facts.OfType<OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1>().All(x=>x.Capabilities!=null),"export includes actual capability contracts without computing readiness");
Check(capture.Facts.All(x=>x.EventId==Guid.Empty&&x.Timestamp>DateTimeOffset.MinValue)&&capture.Versions.All(x=>x>0),"root-owned deterministic identity placeholders and positive source audits");
Check(store.Writes==writes&&store.Outgoing==0,"frozen export performs no mutation/publication/projection read");
foreach(var bad in new[]{request with{Owner="Other"},request with{TenantId=Guid.Empty},request with{GenerationId=Guid.Empty},request with{ChunkSize=101}})
 try{await exporter.ExportAsync(bad,new Capture(),default);throw new Exception("Bad request accepted");}catch(ApiException e){Check(e.Status==422,"invalid frozen request rejected");}
await CanonicalVerification.Run(Check);
Console.WriteLine($"Inventory.Items generation verification complete: {checks} checks passed; actual owner SQLite model.");
sealed class Capture:IFrozenReferenceWriter
{
 public List<IIntegrationEvent> Facts=[];public List<long> Versions=[];
 public Task WriteAsync(IIntegrationEvent fact,string key,long version,CancellationToken ct){Facts.Add(fact);Versions.Add(version);return Task.CompletedTask;}
}
sealed class Execution:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
sealed class ItemsDb(DbContextOptions<ItemsDb> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder b){b.ApplyConfiguration(new ItemGroupConfiguration());b.ApplyConfiguration(new ItemConfiguration());b.ApplyConfiguration(new ItemRevisionConfiguration());b.ApplyConfiguration(new ItemSiteConfiguration());b.ApplyConfiguration(new ItemWarehouseConfiguration());b.ApplyConfiguration(new ItemBarcodeConfiguration());b.ApplyConfiguration(new ItemAlternativeConfiguration());b.AddInventoryItemsSetupEntities();}
}
sealed class Store(ItemsDb db):IModuleStore<InventoryItemsModule>
{
 public int Writes;public int Outgoing;public bool ExportOnly;
 public IQueryable<T> Query<T>()where T:class {if(ExportOnly&&typeof(ProjectionEntity).IsAssignableFrom(typeof(T)))throw new Exception("Frozen exporter read projection");return db.Set<T>();}
 public void Add<T>(T entity)where T:class=>db.Add(entity);
 public void Remove<T>(T entity)where T:class=>throw new Exception("Replay removed business data");
 public async Task<R> WriteAsync<R>(Func<CancellationToken,Task<R>> action,CancellationToken ct=default){Writes++;return await action(ct);}
 public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);
 public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Outgoing++;throw new Exception("Replay emitted outgoing event");}
}
