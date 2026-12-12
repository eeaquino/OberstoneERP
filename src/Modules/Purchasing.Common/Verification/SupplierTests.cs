using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Setup;
using Xunit;
namespace Purchasing.Verification;
public sealed class SupplierTests
{
 [Fact] public async Task PhysicalTablesAndSameOwnerOnlyForeignKeys(){using var f=new Fixture();Assert.Equal(4,f.Db.Model.GetEntityTypes().Count(x=>x.ClrType.Namespace==typeof(SupplySupplier).Namespace));Assert.Single(f.Db.Model.FindEntityType(typeof(SupplierService))!.GetForeignKeys());Assert.Equal(typeof(SupplySupplier),f.Db.Model.FindEntityType(typeof(SupplierService))!.GetForeignKeys().Single().PrincipalEntityType.ClrType);Assert.Equal(0,await f.Db.Set<SupplySupplier>().CountAsync());}
 [Fact] public async Task DraftUnknownReferencesThenApprovalRequiresSnapshots(){using var f=new Fixture();var p=await f.CreateSupplier();var s=await f.CreateService(p.Id);Assert.Equal("Draft",s.Status);await Assert.ThrowsAsync<ApiException>(()=>f.S.Save("supplier-services",new(){Id=s.Id},"approve",Match(s.Version),default));await f.Ready();await f.ApproveSupplier(p);var approved=await f.S.Save("supplier-services",new(){Id=s.Id},"approve",Match(s.Version),default);Assert.Equal("Approved",approved.Status);Assert.True(approved.IsEligible);}
 [Fact] public async Task ExactCompanyReadsHydrateAndCommands(){using var f=new Fixture();var p=await f.CreateSupplier();var other=new Scope(f.Scope.TenantId,Guid.NewGuid(),f.Scope.UserId);var svc=new SupplierCatalogService(f.Store,other);Assert.Empty((await svc.List("suppliers",new(){IncludeInactive=true},false,default)).Items);Assert.Empty(await svc.Hydrate("suppliers",[p.Id],default));await Assert.ThrowsAsync<ApiException>(()=>svc.Save("suppliers",new(){Id=p.Id},"archive",Match(1),default));}
 [Fact] public async Task MissingAndStaleEtagsRollbackOutbox(){using var f=new Fixture();var p=await f.CreateSupplier();var count=await f.Db.Set<Outbox>().CountAsync();await Assert.ThrowsAsync<ApiException>(()=>f.S.Save("suppliers",new(){Id=p.Id,Code="X",Name="X"},"update",new DefaultHttpContext(),default));await Assert.ThrowsAsync<ApiException>(()=>f.S.Save("suppliers",new(){Id=p.Id,Code="X",Name="X"},"update",Match(2),default));Assert.Equal(count,await f.Db.Set<Outbox>().CountAsync());Assert.Equal(1,(await f.S.Get("suppliers",p.Id,default)).Version);}
 [Theory][InlineData(-1)][InlineData(1000000000000)] public async Task RejectInvalidPrices(long price){using var f=new Fixture();var p=await f.CreateSupplier();await Assert.ThrowsAsync<ApiException>(()=>f.S.Save("supplier-services",f.Write(p.Id,price),"create",new DefaultHttpContext(),default));Assert.Empty(await f.Db.Set<SupplierService>().ToListAsync());}
 [Fact] public async Task ExplicitZeroRequiredJson(){Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<SupplierServiceWrite>("{\"Code\":\"S\"}"));Assert.Equal(0,JsonSerializer.Deserialize<SupplierServiceWrite>("{\"UnitPrice\":0}")!.UnitPrice);using var f=new Fixture();var p=await f.CreateSupplier();Assert.Equal(0,(await f.CreateService(p.Id)).UnitPrice);}
 [Fact] public async Task ApprovedEconomicsImmutableButArchiveRetainsQuote(){using var f=new Fixture();await f.Ready();var p=await f.CreateSupplier();await f.ApproveSupplier(p);var s=await f.CreateService(p.Id);s=await f.S.Save("supplier-services",new(){Id=s.Id},"approve",Match(1),default);var changed=f.Write(p.Id,1);changed.Id=s.Id;await Assert.ThrowsAsync<ApiException>(()=>f.S.Save("supplier-services",changed,"update",Match(s.Version),default));var a=await f.S.Save("supplier-services",new(){Id=s.Id},"archive",Match(s.Version),default);Assert.Equal("Archived",a.Status);Assert.Equal(s.UnitPrice,a.UnitPrice);Assert.Empty((await f.S.List("supplier-services",new(),true,default)).Items);Assert.Single(await f.S.Hydrate("supplier-services",[s.Id],default));}
 [Fact] public async Task ProjectionMonotonicIdentityAndTenantGlobalCurrency(){using var f=new Fixture();await f.Ready();var handler=new PurchasingCurrencyReferenceHandler(f.Store);var m=f.CurrencyEvent(2,false);await handler.HandleAsync(m);await handler.HandleAsync(f.CurrencyEvent(1,true));Assert.False((await f.Db.Set<PurchasingCatalogReference>().SingleAsync(x=>x.Id==f.Currency)).IsActive);await Assert.ThrowsAsync<InvalidOperationException>(()=>handler.HandleAsync(m with{Version=3,TenantId=Guid.NewGuid()}));}
 [Fact] public async Task BootstrapAllStatesFreshEventIdsSameVersionBoundedAudit(){using var f=new Fixture();var p=await f.CreateSupplier();await f.S.Save("suppliers",new(){Id=p.Id},"archive",Match(1),default);await f.S.Bootstrap("suppliers",new(){PageSize=1000},default);var first=JsonSerializer.Deserialize<SupplierReferenceChangedV1>((await f.Db.Set<Outbox>().OrderBy(x=>x.Sequence).LastAsync()).Json)!;await f.S.Bootstrap("suppliers",new(){PageSize=1000},default);var second=JsonSerializer.Deserialize<SupplierReferenceChangedV1>((await f.Db.Set<Outbox>().OrderBy(x=>x.Sequence).LastAsync()).Json)!;Assert.True(second.IsDeleted);Assert.Equal(first.Version,second.Version);Assert.NotEqual(first.EventId,second.EventId);Assert.Equal(2,await f.Db.Set<PurchasingBootstrapReceipt>().CountAsync());}
 [Fact] public async Task PermissionDeniedBeforeMutation(){using var f=new Fixture();f.Scope.Allowed=false;await Assert.ThrowsAsync<ApiException>(()=>f.CreateSupplier());Assert.Empty(await f.Db.Set<Outbox>().ToListAsync());}
 [Fact] public async Task DateFilterAndInactiveParentEligibility(){using var f=new Fixture();await f.Ready();var p=await f.CreateSupplier();p=await f.ApproveSupplier(p);var s=await f.CreateService(p.Id);await f.S.Save("supplier-services",new(){Id=s.Id},"approve",Match(1),default);Assert.Single((await f.S.List("supplier-services",new(){EffectiveOn=new(2026,1,1)},true,default)).Items);Assert.Empty((await f.S.List("supplier-services",new(){EffectiveOn=new(2025,1,1)},true,default)).Items);await f.S.Save("suppliers",new(){Id=p.Id},"archive",Match(p.Version),default);Assert.Empty((await f.S.List("supplier-services",new(),true,default)).Items);}
 private static DefaultHttpContext Match(long v){var h=new DefaultHttpContext();h.Request.Headers.IfMatch="\""+v+"\"";return h;}
 private sealed class Fixture:IDisposable
 {
  private readonly SqliteConnection connection=new("Data Source=:memory:");public Db Db{get;}public Store Store{get;}public Scope Scope{get;}=new(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid());public SupplierCatalogService S{get;}public Guid Currency{get;}=Guid.NewGuid();public Guid Uom{get;}=Guid.NewGuid();
  public Fixture(){connection.Open();Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(connection).Options);Db.Database.EnsureCreated();Store=new(Db);S=new(Store,Scope);}
  public Task<SupplierDto> CreateSupplier()=>S.Save("suppliers",new(){Code=" sup ",Name="Supplier"},"create",new DefaultHttpContext(),default);
  public Task<SupplierDto> CreateService(Guid parent)=>S.Save("supplier-services",Write(parent,0),"create",new DefaultHttpContext(),default);
  public SupplierWrite Write(Guid parent,decimal price)=>new(){Code="svc",Name="Service",SupplierId=parent,CurrencyId=Currency,ServiceUomId=Uom,UnitPrice=price,EffectiveFrom=new(2026,1,1),EffectiveTo=new(2026,12,31)};
  public Task<SupplierDto> ApproveSupplier(SupplierDto p)=>S.Save("suppliers",new(){Id=p.Id},"approve",Match(p.Version),default);
  public BootstrapReferenceChangedV1 CurrencyEvent(long v,bool active)=>new(){EventId=Guid.NewGuid(),TenantId=Scope.TenantId,Id=Currency,Version=v,Kind="Currency",Code="USD",Name="Dollar",IsActive=active};
  public async Task Ready(){await new PurchasingScopeReferenceHandler(Store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=Scope.TenantId,CompanyId=Scope.CompanyId,Id=Scope.CompanyId,Version=1,Kind="Company",Code="CO",Name="Company",IsActive=true});await new PurchasingCurrencyReferenceHandler(Store).HandleAsync(CurrencyEvent(1,true));await new PurchasingUomReferenceHandler(Store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=Scope.TenantId,CompanyId=Guid.Empty,Id=Uom,Version=1,Kind="Uom",Code="EA",Name="Each",IsActive=true});}
  public void Dispose(){Db.Dispose();connection.Dispose();}
 }
 private sealed class Scope(Guid tenant,Guid company,Guid user):IRequestScope{public Guid TenantId=>tenant;public Guid CompanyId=>company;public Guid UserId=>user;public bool Allowed=true;public bool HasPermission(string p)=>Allowed;}
 private sealed class Outbox{public int Sequence{get;set;}public Guid EventId{get;set;}public string Json{get;set;}="";}
 private sealed class Db(DbContextOptions<Db> options):DbContext(options){protected override void OnModelCreating(ModelBuilder m){m.AddPurchasingCommonSetupEntities();m.Entity<Outbox>().HasKey(x=>x.Sequence);}}
 private sealed class Store(Db db):IModuleStore<PurchasingCommonModule>
 {
  private bool writing;public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T e)where T:class=>db.Add(e);public void Remove<T>(T e)where T:class=>db.Remove(e);
  public async Task<TResult> WriteAsync<TResult>(Func<CancellationToken,Task<TResult>> action,CancellationToken ct=default){await using var tx=await db.Database.BeginTransactionAsync(ct);writing=true;try{var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}catch{await tx.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}finally{writing=false;}}
  public Task PublishAsync(IIntegrationEvent e,CancellationToken ct=default){if(!writing)throw new InvalidOperationException();db.Add(new Outbox{EventId=e.EventId,Json=JsonSerializer.Serialize(e,e.GetType())});return Task.CompletedTask;}
  public async Task SaveChangesAsync(CancellationToken ct=default)=>await db.SaveChangesAsync(ct);
 }
}
