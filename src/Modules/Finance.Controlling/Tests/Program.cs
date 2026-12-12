using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

SQLitePCL.Batteries_V2.Init();
await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
await using var db=new TestDb(new DbContextOptionsBuilder<TestDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
var scope=new Scope();var store=new Store(db);var service=new DimensionService(store,scope);var scopeHandler=new ControllingScopeReferenceHandler(store);var currencyHandler=new ControllingCurrencyReferenceHandler(store);
void Check(bool condition,string label){if(!condition)throw new Exception(label);Console.WriteLine("PASS "+label);}
async Task Error(Func<Task> action,int status,string label){try{await action();throw new Exception("Expected rejection: "+label);}catch(ApiException e){Check(e.Status==status,label);}}
DefaultHttpContext Context(long? version=null){var c=new DefaultHttpContext();if(version.HasValue)c.Request.Headers.IfMatch=$"\"{version}\"";return c;}
DimensionWriteRequest Request(string code)=>new(){Code=code,Name=code};
var unknown=await service.ValidateAsync("CostCenter",Request("draft"),default);Check(!unknown.IsReady&&unknown.Issues.Any(x=>x.Code=="ReferenceNotReady"),"unknown company cannot fake readiness");
var company=new ScopeReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=scope.CompanyId,Version=1,Kind="Company",Code="C",Name="Company",IsActive=true};await scopeHandler.HandleAsync(company);await scopeHandler.HandleAsync(company);Check(await db.Set<ControllingReceipt>().CountAsync()==1,"durable duplicate receipt");
await scopeHandler.HandleAsync(company with{EventId=Guid.CreateVersion7(),Version=3,IsActive=false});await scopeHandler.HandleAsync(company with{EventId=Guid.CreateVersion7(),Version=2});Check((await service.ReferenceAsync("Company",scope.CompanyId,default)).Status=="Inactive","stale replay cannot resurrect");await scopeHandler.HandleAsync(company with{EventId=Guid.CreateVersion7(),Version=4});
var currency=Guid.CreateVersion7();await currencyHandler.HandleAsync(new(){EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,Id=currency,Version=1,Kind="Currency",Code="USD",Name="Dollar",IsActive=true});
var root=await service.WriteAsync("CostCenter",Request(" root "),"POST",Context(),default);Check(root.Code=="ROOT"&&root.CreatedBy==scope.UserId&&root.Version==1,"normalized identity and server actor");
var snapshot=JsonSerializer.Deserialize<DimensionReferenceChangedV1>((await db.Outbox.SingleAsync()).Json)!;Check(snapshot.Kind=="CostCenter"&&snapshot.Id==root.Id&&snapshot.Version==1&&snapshot.EventId!=Guid.Empty&&snapshot.Timestamp.Offset==TimeSpan.Zero,"exact full published contract");
var childRequest=Request("CHILD");childRequest.ParentId=root.Id;var child=await service.WriteAsync("CostCenter",childRequest,"POST",Context(),default);
var cycle=Request("ROOT");cycle.Id=root.Id;cycle.ParentId=child.Id;await Error(()=>service.WriteAsync("CostCenter",cycle,"PUT",Context(1),default),422,"same-owner hierarchy cycle rejected");
await Error(()=>service.WriteAsync("CostCenter",new(){Id=root.Id},"DELETE",Context(),default),428,"missing mutation ETag");await Error(()=>service.WriteAsync("CostCenter",new(){Id=root.Id},"DELETE",Context(99),default),412,"stale mutation ETag");await Error(()=>service.WriteAsync("CostCenter",new(){Id=root.Id},"DELETE",Context(1),default),409,"parent archive guard");
var cross=Request("BAD");cross.ParentId=Guid.CreateVersion7();await Error(()=>service.WriteAsync("CostCenter",cross,"POST",Context(),default),422,"unknown/cross-scope parent rejected");
var order=Request("ORDER");order.CurrencyId=currency;order.ResponsibleCostCenterId=child.Id;var savedOrder=await service.WriteAsync("InternalOrder",order,"POST",Context(),default);Check(savedOrder.CurrencyId==currency,"internal order uses tenant currency projection");await Error(()=>service.WriteAsync("CostCenter",new(){Id=child.Id},"DELETE",Context(1),default),409,"referenced center archive guarded");
var profit=await service.WriteAsync("ProfitCenter",Request("PROFIT"),"POST",Context(),default);var archived=await service.WriteAsync("ProfitCenter",new(){Id=profit.Id},"DELETE",Context(1),default);Check(archived.IsDeleted&&!archived.IsActive&&await service.Rows("ProfitCenter").AnyAsync(x=>x.Id==profit.Id),"archived hydration and bootstrap tombstone retained");await Error(()=>service.WriteAsync("ProfitCenter",Request("PROFIT"),"POST",Context(),default),409,"archived code reserved");
var count=await db.Outbox.CountAsync();store.FailPublish=true;try{await service.WriteAsync("ProfitCenter",Request("ROLLBACK"),"POST",Context(),default);throw new Exception("Rollback expected");}catch(InvalidOperationException){ }store.FailPublish=false;Check(!await service.Rows("ProfitCenter").AnyAsync(x=>x.Code=="ROLLBACK")&&await db.Outbox.CountAsync()==count,"business and outbox atomically rollback");
await store.WriteAsync(async ct=>{await service.PublishAsync("ProfitCenter",archived,ct);await service.PublishAsync("ProfitCenter",archived,ct);return true;});var boot=await db.Outbox.OrderByDescending(x=>x.Sequence).Take(2).ToArrayAsync();var e1=JsonSerializer.Deserialize<DimensionReferenceChangedV1>(boot[0].Json)!;var e2=JsonSerializer.Deserialize<DimensionReferenceChangedV1>(boot[1].Json)!;Check(e1.EventId!=e2.EventId&&e1.Version==2&&e2.Version==2&&e1.IsDeleted,"bootstrap new IDs preserve versions and tombstones");
var other=new DimensionService(store,new Scope{TenantId=Guid.CreateVersion7(),CompanyId=Guid.CreateVersion7()});Check(!await other.Rows("CostCenter").AnyAsync(),"tenant/company read isolation");
scope.Denied="finance.dimensions.create";await Error(()=>service.WriteAsync("ProfitCenter",Request("DENIED"),"POST",Context(),default),403,"command permission checked");scope.Denied=null;
var weak=Context();weak.Request.Headers.IfMatch="W/\"1\"";await Error(()=>service.WriteAsync("CostCenter",new(){Id=root.Id},"DELETE",weak,default),400,"weak ETag rejected");
Check(db.Model.GetEntityTypes().All(x=>x.ClrType.Assembly==typeof(FinanceControllingModule).Assembly||x.ClrType==typeof(Outbox)),"model has no external owner entity dependencies");
var currencyRetired=new BootstrapReferenceChangedV1{EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,Id=currency,Version=2,Kind="Currency",Code="USD",Name="Dollar",IsActive=false,IsDeleted=true};await currencyHandler.HandleAsync(currencyRetired);var invalidated=JsonSerializer.Deserialize<DimensionReferenceChangedV1>((await db.Outbox.OrderByDescending(x=>x.Sequence).FirstAsync()).Json)!;Check(invalidated.Id==savedOrder.Id&&!invalidated.IsActive&&invalidated.Version==2&&invalidated.CausationId==currencyRetired.EventId,"currency retirement atomically invalidates published order evidence");var before=await db.Outbox.CountAsync();await currencyHandler.HandleAsync(currencyRetired);Check(await db.Outbox.CountAsync()==before,"duplicate reference side effects deduplicated");
Console.WriteLine("All isolated controlling tests passed.");

sealed class Scope:IRequestScope
{
 public Guid TenantId{get;init;}=Guid.CreateVersion7();public Guid CompanyId{get;init;}=Guid.CreateVersion7();public Guid UserId{get;init;}=Guid.CreateVersion7();public string? Denied{get;set;}public bool HasPermission(string permission)=>permission!=Denied;
}
sealed class Outbox{public int Sequence{get;set;}public Guid EventId{get;set;}public string Json{get;set;}="";}
sealed class TestDb(DbContextOptions<TestDb> options):DbContext(options)
{
 public DbSet<Outbox> Outbox=>Set<Outbox>();
 protected override void OnModelCreating(ModelBuilder model){model.AddControllingSetupEntities();model.Entity<Outbox>().HasKey(x=>x.Sequence);model.Entity<Outbox>().HasIndex(x=>x.EventId).IsUnique();}
}
sealed class Store(TestDb db):IModuleStore<FinanceControllingModule>
{
 public bool FailPublish{get;set;}private bool writing;
 public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T e)where T:class=>db.Add(e);public void Remove<T>(T e)where T:class=>db.Remove(e);
 public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)
 {
  await using var tx=await db.Database.BeginTransactionAsync(ct);writing=true;try{var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}catch{await tx.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}finally{writing=false;}
 }
 public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);
 public async Task PublishAsync(IIntegrationEvent e,CancellationToken ct=default){if(!writing||FailPublish)throw new InvalidOperationException("Publication failed.");db.Outbox.Add(new(){EventId=e.EventId,Json=JsonSerializer.Serialize(e,e.GetType())});await db.SaveChangesAsync(ct);}
}
