using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using System.Text.Json;

using var connection=new SqliteConnection("Data Source=:memory:");connection.Open();
using var db=new SourceDb(new DbContextOptionsBuilder<SourceDb>().UseSqlite(connection).Options);db.Database.EnsureCreated();
var tenant=Guid.NewGuid();var company=Guid.NewGuid();var company2=Guid.NewGuid();var foreign=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
var checks=0;
void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
FrozenExportRequest Request(string owner,int chunk=37)=>new(Guid.NewGuid(),Guid.NewGuid(),tenant,owner,Guid.NewGuid(),1,chunk);
async Task Unknown(Func<Task> action){try{await action();throw new Exception("Expected FrozenSourceUnknown");}catch(InvalidOperationException e){Check(e.Message.Contains("FrozenSourceUnknown"),e.Message);}}
BillOfMaterial Draft(int i,Guid scopeTenant,Guid scopeCompany)=>new(){Id=Guid.NewGuid(),TenantId=scopeTenant,CompanyId=scopeCompany,BomFamilyId=Guid.NewGuid(),AssemblyItemId=Guid.NewGuid(),Code="B"+i,Name="BOM",VersionLabel="A",Version=1,EffectiveFrom=new(2026,1,1),CreatedAt=now.UtcDateTime};
for(var i=0;i<1003;i++)db.Add(Draft(i,tenant,i%2==0?company:company2));db.Add(Draft(2000,foreign,company));await db.SaveChangesAsync();
var bomStore=new ReadStore<BillOfMaterialsModule>(db);var bom=new BomFrozenReferenceExporter(bomStore);var sink=new Sink();
await bom.ExportAsync(Request(bom.Owner),sink,default);
Check(sink.Facts.Count==1003,"No first-1000 truncation");Check(sink.Facts.Select(x=>x.Key).Distinct().Count()==1003,"Stable unique facet keys");Check(sink.Facts.All(x=>((BomVersionChangedV1)x.Fact).TenantId==tenant),"Tenant hiding");Check(sink.Facts.Select(x=>((BomVersionChangedV1)x.Fact).CompanyId).Distinct().Count()==2,"Includes both owned companies");Check(bomStore.Mutations==0,"No writes/publish through source store");
var target=await db.Boms.FirstAsync(x=>x.TenantId==tenant);var component=new BomComponentSnapshotV1(Guid.NewGuid(),10,Guid.NewGuid(),null,"None",Guid.NewGuid(),1,0,0,false,false,"Material",null,[]);
var snapshot=new BomSnapshotV1(target.Id,target.BomFamilyId,target.AssemblyItemId,null,null,target.Code,"A",target.EffectiveFrom,null,1,Guid.NewGuid(),1,"Manufacturing",[component]);
var pins=new[]{new BomSourceVersionV1("Part",target.AssemblyItemId,2)};var released=new BomVersionReleasedV1{TenantId=tenant,CompanyId=target.CompanyId,Id=target.Id,Version=4,BomFamilyId=target.BomFamilyId,PartId=target.AssemblyItemId,VersionLabel="A",EffectiveFrom=target.EffectiveFrom,SnapshotJson=JsonSerializer.Serialize(snapshot),SourceVersions=pins};
target.ReleasedAt=now;target.ApprovedAt=now.UtcDateTime;target.ReleasedSourceVersion=4;target.ReleasedSnapshotJson=released.SnapshotJson;target.ReleasedSourceVersionsJson=JsonSerializer.Serialize(pins);target.ReleasedEventJson=JsonSerializer.Serialize(released);target.Version=7;target.Status=BOMStatus.Archived;target.IsActive=false;target.IsDeleted=true;await db.SaveChangesAsync();db.ChangeTracker.Clear();sink=new();await bom.ExportAsync(Request(bom.Owner,100),sink,default);
var changed=(BomVersionChangedV1)sink.Facts.Single(x=>x.Key==$"bom/{target.Id:D}/eligibility").Fact;var historical=(BomVersionReleasedV1)sink.Facts.Single(x=>x.Key==$"bom/{target.Id:D}/release").Fact;
Check(!changed.IsActive&&changed.Status=="Archived"&&changed.Version==7,"Archived/deleted current eligibility retained");Check(historical.Version==4&&historical.SnapshotJson==released.SnapshotJson&&historical.SourceVersions.SequenceEqual(pins),"Original executable release facets survive newer tombstone");
target=await db.Boms.FindAsync(target.Id)??throw new Exception();target.ReleasedSourceVersion=null;await db.SaveChangesAsync();await Unknown(()=>bom.ExportAsync(Request(bom.Owner),new Sink(),default));target.ReleasedSourceVersion=4;target.ReleasedSnapshotJson="{}";await db.SaveChangesAsync();await Unknown(()=>bom.ExportAsync(Request(bom.Owner),new Sink(),default));target.ReleasedSnapshotJson=released.SnapshotJson;await db.SaveChangesAsync();
using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{await bom.ExportAsync(Request(bom.Owner),new Sink(),canceled.Token);throw new Exception("Expected cancel");}catch(OperationCanceledException){checks++;}}
Check((await db.Boms.SingleAsync(x=>x.Id==target.Id)).Version==7,"Export does not advance master version");Check(bomStore.Mutations==0,"Failed/canceled exports no writes");
await RoutingChecks.Run(db,tenant,company,company2,foreign,Check,Unknown);
var registry=new ServiceCollection().AddBillOfMaterialsSetup().AddRoutingSetup();Check(registry.Count(x=>x.ServiceType==typeof(IFrozenReferenceExporter))==2,"Both real exporters registered");
Console.WriteLine($"Frozen source export checks: {checks} passed (test-owned SQLite, no outbox).");
await BomCanonicalVerification.RunAsync();

public sealed class SourceDb(DbContextOptions<SourceDb> options):DbContext(options)
{
 public DbSet<BillOfMaterial> Boms=>Set<BillOfMaterial>(); public DbSet<RoutingHeader> Routings=>Set<RoutingHeader>();
 protected override void OnModelCreating(ModelBuilder b){b.Entity<BillOfMaterial>().Ignore(x=>x.Components).HasKey(x=>x.Id);b.Entity<RoutingHeader>().Ignore(x=>x.Operations).HasKey(x=>x.Id);}
}
public sealed class ReadStore<T>(SourceDb db):IModuleStore<T> where T:class
{
 public int Mutations {get;private set;}
 public IQueryable<E> Query<E>() where E:class=>db.Set<E>();
 public void Add<E>(E entity)where E:class{Mutations++;throw new Exception("Exporter wrote source");}public void Remove<E>(E entity)where E:class{Mutations++;throw new Exception("Exporter removed source");}
 public Task<R> WriteAsync<R>(Func<CancellationToken,Task<R>> action,CancellationToken ct=default){Mutations++;throw new Exception("Exporter starts own transaction");}
 public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Mutations++;throw new Exception("Exporter republished");} public Task SaveChangesAsync(CancellationToken ct=default){Mutations++;throw new Exception("Exporter saved");}
}
public sealed class Sink:IFrozenReferenceWriter
{
 public List<(IIntegrationEvent Fact,string Key,long Version)> Facts {get;}=[];
 public Task WriteAsync(IIntegrationEvent fact,string stableSourceKey,long sourceVersion,CancellationToken ct){ct.ThrowIfCancellationRequested();Facts.Add((fact,stableSourceKey,sourceVersion));return Task.CompletedTask;}
}
