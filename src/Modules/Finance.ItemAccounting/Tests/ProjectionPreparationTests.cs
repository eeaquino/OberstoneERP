using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.Finance;

public sealed class ProjectionPreparationTests
{
 static readonly Type[] References=[typeof(AccountProjection),typeof(PartProjection),typeof(GroupProjection),typeof(ScopeProjection),typeof(DimensionProjection),typeof(CostingProjection),typeof(CurrencyProjection),typeof(AdjustmentTypeProjection)];
 static readonly Type[] Business=[typeof(PostingProfile),typeof(PostingGroup),typeof(AssignmentScopeGuard),typeof(AccountingAssignment),typeof(AdjustmentPostingPolicy),typeof(ResolutionSnapshot)];

 [Fact] public async Task SqliteAllReferenceAndReceiptIdentitiesCoexistAcrossGenerationsAndCompanies()
 {
  await using var f=await Fixture.Create();var id=Guid.NewGuid();var eventId=Guid.NewGuid();var next=Guid.NewGuid();var otherCompany=Guid.NewGuid();
  foreach(var generation in new[]{ProjectionGenerations.Legacy,next})
  foreach(var company in new[]{f.Company,otherCompany})
  {
   foreach(var type in References)
   {
    var row=(ProjectionEntity)Activator.CreateInstance(type)!;row.Id=id;row.TenantId=f.Tenant;row.CompanyId=company;row.GenerationId=generation;f.Db.Add(row);
   }
   f.Db.Add(new HandlerReceipt{Id=id,TenantId=f.Tenant,CompanyId=company,GenerationId=generation,Handler="same-fact",EventId=eventId});
  }
  await f.Db.SaveChangesAsync();f.Db.ChangeTracker.Clear();
  foreach(var type in References.Append(typeof(HandlerReceipt)))
  {
   var entity=f.Db.Model.FindEntityType(type)!;
   Assert.Equal(new[]{"TenantId","CompanyId","GenerationId","Id"},entity.FindPrimaryKey()!.Properties.Select(x=>x.Name));
   foreach(var index in entity.GetIndexes().Where(x=>x.IsUnique))Assert.Equal(new[]{"TenantId","CompanyId","GenerationId"},index.Properties.Take(3).Select(x=>x.Name));
  }
  Assert.Equal(4,await f.Db.Set<AccountProjection>().CountAsync());Assert.Equal(4,await f.Db.Set<HandlerReceipt>().CountAsync());
  Assert.Equal(next,(await f.Db.Set<AccountProjection>().SingleAsync(x=>x.Id==id && x.CompanyId==otherCompany && x.GenerationId==next)).GenerationId);
  f.Db.Add(new HandlerReceipt{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,GenerationId=next,Handler="same-fact",EventId=eventId});
  await Assert.ThrowsAsync<DbUpdateException>(()=>f.Db.SaveChangesAsync());
  foreach(var type in Business)
  {
   var entity=f.Db.Model.FindEntityType(type)!;Assert.Equal(new[]{"Id"},entity.FindPrimaryKey()!.Properties.Select(x=>x.Name));Assert.Null(entity.FindProperty("GenerationId"));
  }
 }

 [Fact] public async Task StandbyReferenceWritersPreserveEveryBusinessRowAndOutboxAndDoNotConsumeLiveCache()
 {
  await using var f=await Fixture.Create();var partId=Guid.NewGuid();
  foreach(var type in Business)
  {
   var row=(SetupEntity)Activator.CreateInstance(type)!;row.Id=Guid.NewGuid();row.TenantId=f.Tenant;row.CompanyId=f.Company;row.Version=17;
   if(row is ResolutionSnapshot cache){cache.PartId=partId;cache.IsReady=true;cache.ResultJson="{\"legacy\":true}";}
   f.Db.Add(row);
  }
  f.Db.Add(new Outbox{Id=Guid.NewGuid(),Payload="untouched"});await f.Db.SaveChangesAsync();
  var before=Business.ToDictionary(x=>x,x=>f.Db.ChangeTracker.Entries().Single(e=>e.Entity.GetType()==x).CurrentValues.ToObject());
  var generation=Guid.NewGuid();f.Execution.Current=Scope(f,generation,ProjectionExecutionKind.StandbyReplay);
  var writer=new ReferenceWriter(f.Store,f.Accounting,f.Execution);var fact=Guid.NewGuid();
  await writer.ApplyAsync<AccountProjection>(fact,f.Tenant,f.Company,Guid.NewGuid(),1,"account",x=>x.Code="A",default);
  await writer.ApplyAsync<PartProjection>(fact,f.Tenant,f.Company,partId,1,"part",x=>x.ClassificationKnown=true,default);
  await writer.ApplyAsync<GroupProjection>(fact,f.Tenant,f.Company,Guid.NewGuid(),1,"group",x=>x.Name="G",default);
  await writer.ApplyAsync<ScopeProjection>(fact,f.Tenant,f.Company,f.Company,1,"company",x=>x.Kind="Company",default);
  await writer.ApplyAsync<DimensionProjection>(fact,f.Tenant,f.Company,Guid.NewGuid(),1,"dimension",x=>x.Kind="CostCenter",default);
  await writer.ApplyAsync<CostingProjection>(fact,f.Tenant,f.Company,Guid.NewGuid(),1,"costing",x=>x.PartId=partId,default);
  var adjustment=new AdjustmentTypeReferenceHandler(writer);
  await adjustment.HandleAsync(new CostAdjustmentTypeChangedV1{Code="GAIN",Name="Gain",EventId=fact,TenantId=f.Tenant,CompanyId=f.Company,Id=Guid.NewGuid(),Version=1,Direction="Increase",IsActive=true});
  await new CurrencyReferenceHandler(f.Store,f.Accounting,f.Execution).HandleAsync(new BootstrapReferenceChangedV1{Name="Euro",EventId=fact,TenantId=f.Tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Version=1,Kind="Currency",Code="EUR",IsActive=true});
  await f.Accounting.InvalidateAsync(f.Tenant,f.Company,default);
  var context=new ResolutionContext(f.Tenant,f.Company,partId,null,null,DateOnly.FromDateTime(DateTime.UtcNow));
  await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Accounting.CaptureAsync(new RequestScope(f.Tenant,f.Company),context,default));
  var result=await f.Accounting.ResolveAsync(context,null,default);
  Assert.False(result.IsReady);Assert.Contains(result.Issues,x=>x.Code=="ReferenceNotReady");
  foreach(var type in Business)
  {
   var entry=f.Db.ChangeTracker.Entries().Single(e=>e.Entity.GetType()==type);Assert.Equal(17,((SetupEntity)entry.Entity).Version);
   foreach(var property in entry.Metadata.GetProperties())Assert.Equal(property.PropertyInfo!.GetValue(before[type]),entry.Property(property.Name).CurrentValue);
  }
  Assert.Equal(8,await f.Db.Set<HandlerReceipt>().CountAsync());Assert.All(await f.Db.Set<HandlerReceipt>().ToListAsync(),x=>Assert.Equal(generation,x.GenerationId));
  Assert.Equal(1,await f.Db.Set<ResolutionSnapshot>().CountAsync());Assert.Equal("untouched",(await f.Db.Set<Outbox>().SingleAsync()).Payload);
 }

 [Fact] public async Task SameFactIsAppliedOncePerGenerationAndMonotonicGuardsRemainStrict()
 {
  await using var f=await Fixture.Create();var id=Guid.NewGuid();var fact=Guid.NewGuid();var writer=new ReferenceWriter(f.Store,f.Accounting,f.Execution);
  foreach(var generation in new[]{ProjectionGenerations.Legacy,Guid.NewGuid()})
  {
   f.Execution.Current=Scope(f,generation,ProjectionExecutionKind.StandbyReplay);
   await writer.ApplyAsync<AccountProjection>(fact,f.Tenant,f.Company,id,5,"account",x=>x.Code="canonical",default);
   await writer.ApplyAsync<AccountProjection>(fact,f.Tenant,f.Company,id,6,"account",x=>x.Code="duplicate",default);
   await writer.ApplyAsync<AccountProjection>(Guid.NewGuid(),f.Tenant,f.Company,id,5,"account",x=>x.Code="same-version",default);
   await writer.ApplyAsync<AccountProjection>(Guid.NewGuid(),f.Tenant,f.Company,id,4,"account",x=>x.Code="older",default);
  }
  Assert.Equal(2,await f.Db.Set<AccountProjection>().CountAsync());Assert.All(await f.Db.Set<AccountProjection>().ToListAsync(),x=>{Assert.Equal(5,x.Version);Assert.Equal("canonical",x.Code);});Assert.Equal(6,await f.Db.Set<HandlerReceipt>().CountAsync());
 }

 [Fact] public async Task ReadOnlyScopesRejectAllWriterEffectsBeforeTransactionAndCacheWrites()
 {
  await using var f=await Fixture.Create();
  foreach(var kind in new[]{ProjectionExecutionKind.FrozenExport,ProjectionExecutionKind.DerivedExportReconciliation})
  {
   f.Execution.Current=Scope(f,Guid.NewGuid(),kind);var writer=new ReferenceWriter(f.Store,f.Accounting,f.Execution);
   await Assert.ThrowsAsync<InvalidOperationException>(()=>writer.ApplyAsync<AccountProjection>(Guid.NewGuid(),f.Tenant,f.Company,Guid.NewGuid(),1,"account",x=>x.Code="forbidden",default));
   await Assert.ThrowsAsync<InvalidOperationException>(()=>new CurrencyReferenceHandler(f.Store,f.Accounting,f.Execution).HandleAsync(new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),Code="EUR",Name="Euro",TenantId=f.Tenant,Id=Guid.NewGuid(),Kind="Currency",Version=1,IsActive=true}));
   await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Accounting.InvalidateAsync(f.Tenant,f.Company,default));
   await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Accounting.CaptureAsync(new RequestScope(f.Tenant,f.Company),new(f.Tenant,f.Company,Guid.NewGuid(),null,null,DateOnly.FromDateTime(DateTime.UtcNow)),default));
  }
  Assert.Equal(0,f.Store.Writes);Assert.Empty(f.Db.ChangeTracker.Entries());Assert.Equal(0,await f.Db.Set<Outbox>().CountAsync());
 }

 [Fact] public async Task NullLegacyAndCurrentLiveStillInvalidateAndPublishWhileShadowResolutionUsesOnlyItsGeneration()
 {
  await using var f=await Fixture.Create();var id=Guid.NewGuid();var writer=new ReferenceWriter(f.Store,f.Accounting,f.Execution);
  await writer.ApplyAsync<PartProjection>(Guid.NewGuid(),f.Tenant,f.Company,id,1,"part",x=>x.Name="legacy",default);
  Assert.Equal(1,await f.Db.Set<ResolutionSnapshot>().CountAsync());Assert.Equal(1,await f.Db.Set<Outbox>().CountAsync());
  f.Execution.Current=Scope(f,ProjectionGenerations.Legacy,ProjectionExecutionKind.CurrentEvent);
  await writer.ApplyAsync<PartProjection>(Guid.NewGuid(),f.Tenant,f.Company,id,2,"part",x=>x.Name="live",default);
  Assert.Equal(2,await f.Db.Set<ResolutionSnapshot>().CountAsync());Assert.Equal(2,await f.Db.Set<Outbox>().CountAsync());
  f.Execution.Current=Scope(f,Guid.NewGuid(),ProjectionExecutionKind.StandbyReplay);
  var missing=await f.Accounting.ResolveAsync(new(f.Tenant,f.Company,id,null,null,DateOnly.FromDateTime(DateTime.UtcNow)),null,default);Assert.Equal(0,missing.PartSourceVersion);Assert.False(missing.IsReady);
  await writer.ApplyAsync<PartProjection>(Guid.NewGuid(),f.Tenant,f.Company,id,3,"part",x=>x.Name="shadow",default);
  var shadow=await f.Accounting.ResolveAsync(new(f.Tenant,f.Company,id,null,null,DateOnly.FromDateTime(DateTime.UtcNow)),null,default);Assert.Equal(3,shadow.PartSourceVersion);
  Assert.Equal(2,await f.Db.Set<ResolutionSnapshot>().CountAsync());Assert.Equal(2,await f.Db.Set<Outbox>().CountAsync());
 }

 [Fact] public void RegistryContainsOnlyTheTenConcreteUpstreamProjectionHandlers()
 {
  var services=new ServiceCollection().AddItemAccountingSetup();var entries=services.Where(x=>x.ServiceType==typeof(ProjectionHandlerRegistration)).Select(x=>(ProjectionHandlerRegistration)x.ImplementationInstance!).ToArray();
  Assert.Equal(10,entries.Length);var registry=new ProjectionHandlerRegistry(entries);
  foreach(var entry in entries){Assert.Equal("Finance.ItemAccounting",entry.Owner);Assert.Equal(RebuildHandlerRole.Projection,entry.Role);Assert.True(typeof(IIntegrationEventHandler<>).MakeGenericType(entry.EventType).IsAssignableFrom(entry.HandlerType));Assert.Same(entry,registry.Find(entry.HandlerType,entry.EventType));}
  Assert.Contains(entries,x=>x.HandlerType==typeof(CurrencyReferenceHandler));Assert.Contains(entries,x=>x.HandlerType==typeof(AdjustmentTypeReferenceHandler));
 }

 static ProjectionExecutionScope Scope(Fixture f,Guid generation,ProjectionExecutionKind kind)=>new("Finance.ItemAccounting",f.Tenant,f.Company,generation,kind,Guid.NewGuid(),1);
 sealed class RequestScope(Guid tenant,Guid company):IRequestScope {public Guid TenantId=>tenant;public Guid CompanyId=>company;public Guid UserId=>Guid.Empty;public bool HasPermission(string permission)=>false;}
 sealed class Execution:IProjectionExecutionContext {public ProjectionExecutionScope? Current{get;set;}}
 sealed class Outbox {public Guid Id{get;set;}public string Payload{get;set;}="";}
 sealed class Db(DbContextOptions<Db> options):DbContext(options)
 {
  protected override void OnModelCreating(ModelBuilder model){model.AddItemAccountingSetupEntities();model.Entity<Outbox>().HasKey(x=>x.Id);}
 }
 sealed class Store(Db db):IModuleStore<FinanceItemAccountingModule>
 {
  public int Writes{get;private set;}
  public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T row)where T:class=>db.Add(row);public void Remove<T>(T row)where T:class=>db.Remove(row);public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);
  public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){db.Add(new Outbox{Id=message.EventId,Payload=message.GetType().Name});return Task.CompletedTask;}
  public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;await using var tx=await db.Database.BeginTransactionAsync(ct);var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Guid Tenant{get;}=Guid.NewGuid();public Guid Company{get;}=Guid.NewGuid();public Execution Execution{get;}=new();public Db Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public AccountingService Accounting{get;private set;}=null!;SqliteConnection connection=null!;
  public static async Task<Fixture> Create(){var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(f.connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);f.Accounting=new(f.Store,f.Execution);return f;}
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
