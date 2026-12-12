using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Setup;
using System.Data.Common;

var checks=0;
void Check(bool value,string name){if(!value)throw new Exception(name);checks++;}
await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
var bounds=new QueryBounds();await using var db=new Masters(new DbContextOptionsBuilder<Masters>().UseSqlite(connection).AddInterceptors(bounds).Options);
await db.Database.EnsureCreatedAsync();
var tenant=Guid.NewGuid();var foreign=Guid.NewGuid();var company=Guid.NewGuid();var otherCompany=Guid.NewGuid();var time=new DateTime(2025,2,3,4,5,6,DateTimeKind.Utc);
for(var i=0;i<203;i++)db.Add(new UnitOfMeasure{Id=Guid.NewGuid(),TenantId=tenant,Version=i+3,Code="U"+i,Name="Uom "+i,DecimalPlaces=6,UomClass=UomClass.Weight,IsActive=i%2==0,IsDeleted=i%3==0,CreatedAt=time});
db.Add(new UnitOfMeasure{Id=Guid.NewGuid(),TenantId=foreign,Code="FOREIGN",Name="Hidden"});
var uoms=db.ChangeTracker.Entries<UnitOfMeasure>().Where(x=>x.Entity.TenantId==tenant).Select(x=>x.Entity).ToArray();
var global=new UnitOfMeasureConversion{Id=Guid.NewGuid(),TenantId=tenant,Version=11,CompanyId=Guid.Empty,BaseUomId=uoms[0].Id,TargetUomId=uoms[1].Id,ConversionFactor=12.345678m,IsActive=false,IsDeleted=true,CreatedAt=time};
var specific=new UnitOfMeasureConversion{Id=Guid.NewGuid(),TenantId=tenant,Version=12,CompanyId=otherCompany,ItemId=Guid.NewGuid(),BaseUomId=uoms[1].Id,TargetUomId=uoms[2].Id,ConversionFactor=2m,CreatedAt=time};
db.AddRange(global,specific);
var wh=new Warehouse{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,SiteId=Guid.NewGuid(),Version=21,Code="W1",Name="Inactive warehouse",IsActive=false,IsDeleted=true,WarehouseType=WarehouseType.Quarantine,CreatedAt=time};
var wh2=new Warehouse{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=otherCompany,SiteId=Guid.NewGuid(),Version=22,Code="W2",Name="Other company",CreatedAt=time};
db.AddRange(wh,wh2);
var location=new StorageLocation{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,WarehouseId=wh.Id,Version=31,Code="LOC",IsActive=false,IsDeleted=true,CreatedAt=time};
var bin=new StorageBin{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,WarehouseId=wh.Id,StorageLocationId=location.Id,Version=41,Code="BIN",IsActive=false,IsDeleted=true,BinType=StorageBinType.PickFace,MaxWeightCapacity=123.456m,MaxVolumeCapacity=5.678m,MaxItemQuantity=12.3456m,MaxSkuCount=3,CreatedAt=time};
db.AddRange(location,bin);await db.SaveChangesAsync();db.ChangeTracker.Clear();
var original=await db.Set<UnitOfMeasure>().IgnoreQueryFilters().OrderBy(x=>x.Id).Select(x=>x.Version).ToArrayAsync();
var store=new Store(db);var exporter=new InventoryCommonFrozenReferenceExporter(store);var request=new FrozenExportRequest(Guid.NewGuid(),Guid.NewGuid(),tenant,exporter.Owner,Guid.NewGuid(),1);
var writer=new Capture();bounds.Observe=true;await exporter.ExportAsync(request,writer,CancellationToken.None);bounds.Observe=false;
Check(writer.Facts.Count==209,"Complete source stream beyond first100 without source outbox/projections");
Check(writer.Facts.All(x=>((InventoryReferenceChangedV1)x.Fact).TenantId==tenant),"Explicit requester tenant excludes foreign masters");
Check(writer.Facts.Select(x=>x.Key).Distinct().Count()==209,"Facet+ID source keys unique");
Check(writer.Facts.All(x=>x.Fact.EventId==Guid.Empty&&x.Version>0&&x.Version==((InventoryReferenceChangedV1)x.Fact).Version),"Actual versions, root owns event identity");
Check(writer.Facts.All(x=>x.Fact.Timestamp==new DateTimeOffset(time)),"Source timestamps frozen from authority, no clock");
var facts=writer.Facts.Select(x=>(InventoryReferenceChangedV1)x.Fact).ToArray();
Check(facts.Where(x=>x.Kind=="Uom").All(x=>x.CompanyId==Guid.Empty&&x.DecimalPlaces==6&&x.UomClass==(int)UomClass.Weight),"Global Uom precision/dimension preserved");
var g=facts.Single(x=>x.Id==global.Id);Check(g.CompanyId==Guid.Empty&&g.ItemId==null&&g.ConversionFactor==12.345678m&&g.IsDeleted&&!g.IsActive,"Global conversion tombstone economics exact");
var s=facts.Single(x=>x.Id==specific.Id);Check(s.CompanyId==otherCompany&&s.ItemId==specific.ItemId&&s.BaseUomId==uoms[1].Id,"Item-company conversion included across companies");
Check(facts.Single(x=>x.Id==wh.Id).WarehouseType==(int)WarehouseType.Quarantine,"Warehouse typed contract");
Check(facts.Single(x=>x.Id==location.Id).SiteId==wh.SiteId&&facts.Single(x=>x.Id==location.Id).WarehouseId==wh.Id,"Location parent from authoritative deleted warehouse");
var b=facts.Single(x=>x.Id==bin.Id);Check(b.SiteId==wh.SiteId&&b.StorageLocationId==location.Id&&b.BinType==(int)StorageBinType.PickFace&&b.MaxWeightCapacity==123.456m&&b.MaxVolumeCapacity==5.678m&&b.MaxItemQuantity==12.3456m&&b.MaxSkuCount==3&&b.IsDeleted,"Bin full contract capacities/parent pins/tombstone");
Check(facts.Where(x=>x.Kind=="Warehouse").Select(x=>x.CompanyId).Distinct().Count()==2,"All companies enumerated");
var currentVersions=await db.Set<UnitOfMeasure>().IgnoreQueryFilters().OrderBy(x=>x.Id).Select(x=>x.Version).ToArrayAsync();
Check(original.SequenceEqual(currentVersions),"Business source versions unchanged");
Check(store.Writes==0&&store.Publishes==0,"No mutations or outbox publication");
Check(exporter.ContractTypes.SequenceEqual(new[]{typeof(InventoryReferenceChangedV1)}),"Explicit owner source stream manifest");
var repeat=new Capture();await exporter.ExportAsync(request with{ChunkSize=17},repeat,CancellationToken.None);Check(writer.Facts.Select(x=>(x.Key,x.Version,x.Fact.Timestamp)).SequenceEqual(repeat.Facts.Select(x=>(x.Key,x.Version,x.Fact.Timestamp))),"Chunk size changes no source identity/order");
foreach(var invalid in new[]{request with{Owner="Wrong"},request with{OperationId=Guid.Empty},request with{GenerationId=Guid.Empty},request with{ChunkSize=101},request with{ClaimNumber=0}}){try{await exporter.ExportAsync(invalid,new Capture(),CancellationToken.None);throw new Exception("Invalid request accepted");}catch(ApiException e){Check(e.Status==422,"Trusted request validated");}}
using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{await exporter.ExportAsync(request,new Capture(),canceled.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){checks++;}}
var unknown=new UnitOfMeasure{Id=Guid.NewGuid(),TenantId=tenant,Version=0,Code="LEGACY",Name="Unknown version"};db.Add(unknown);await db.SaveChangesAsync();
try{await exporter.ExportAsync(request,new Capture(),CancellationToken.None);throw new Exception("Unknown version invented");}catch(InvalidOperationException e){Check(e.Message.Contains("source version"),"Zero version fails closed");}
db.Remove(unknown);await db.SaveChangesAsync();wh=db.Set<Warehouse>().IgnoreQueryFilters().Single(x=>x.Id==wh.Id);wh.Version=0;await db.SaveChangesAsync();
try{await exporter.ExportAsync(request,new Capture(),CancellationToken.None);throw new Exception("Unknown parent/version invented");}catch(InvalidOperationException){checks++;}
Check(bounds.Reads>=9,"Bounded GUID keyset SQL source pages and bounded parent lookup");
Console.WriteLine($"Inventory.Common frozen source export: {checks} checks passed; disposable SQLite only, not whole rebuild proof.");

sealed class Masters(DbContextOptions<Masters> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder m)
 {
  m.Entity<UnitOfMeasure>().Ignore(x=>x.BaseConversions).Ignore(x=>x.TargetConversions).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<UnitOfMeasureConversion>().Ignore(x=>x.BaseUom).Ignore(x=>x.TargetUom).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<Warehouse>().Ignore(x=>x.Company).Ignore(x=>x.Site).Ignore(x=>x.StorageLocations).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<StorageLocation>().Ignore(x=>x.Company).Ignore(x=>x.Warehouse).Ignore(x=>x.StorageZone).Ignore(x=>x.StorageBins).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<StorageBin>().Ignore(x=>x.Company).Ignore(x=>x.Warehouse).Ignore(x=>x.StorageLocation).HasQueryFilter(x=>!x.IsDeleted);
 }
}
sealed class Store(Masters db):IModuleStore<InventoryCommonModule>
{
 public int Writes,Publishes;
 public IQueryable<T> Query<T>() where T:class=>db.Set<T>();
 public void Add<T>(T row)where T:class{Writes++;throw new Exception("Source exporter wrote");}
 public void Remove<T>(T row)where T:class{Writes++;throw new Exception("Source exporter removed");}
 public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;throw new Exception("Coordinator owns transaction");}
 public Task SaveChangesAsync(CancellationToken ct=default){Writes++;throw new Exception("Source exporter saved");}
 public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Publishes++;throw new Exception("Source exporter published");}
}
sealed class Capture:IFrozenReferenceWriter
{
 public List<(IIntegrationEvent Fact,string Key,long Version)> Facts=[];
 public Task WriteAsync(IIntegrationEvent fact,string key,long version,CancellationToken ct){ct.ThrowIfCancellationRequested();Facts.Add((fact,key,version));return Task.CompletedTask;}
}
sealed class QueryBounds:DbCommandInterceptor
{
 public bool Observe;public int Reads;
 public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
 {
  if(Observe){Reads++;if(!command.CommandText.Contains("LIMIT"))throw new Exception("Unbounded source query");if(command.Parameters.Cast<DbParameter>().Any(x=>x.Value is int n&&n>100))throw new Exception("Page exceeds100");}
  return ValueTask.FromResult(result);
 }
}
