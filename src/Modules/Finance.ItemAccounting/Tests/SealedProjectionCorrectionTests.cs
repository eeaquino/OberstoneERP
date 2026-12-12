using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.Finance;

public sealed class SealedProjectionCorrectionTests
{
 [Fact] public async Task AllTenRealHandlersAcceptMatchingSealedAuthAndDerivedEqualVersionWithoutChangingOwnBusinessOrOutgoing()
 {
  await using var f=await Fixture.Create();var ids=Enumerable.Range(0,10).Select(_=>Guid.NewGuid()).ToArray();ids[4]=f.Company;
  var rows=new ProjectionEntity[]{new AccountProjection(),new PartProjection(),new GroupProjection(),new ScopeProjection(),new ScopeProjection(),new ScopeProjection(),new DimensionProjection(),new CostingProjection(),new AdjustmentTypeProjection(),new CurrencyProjection()};
  for(var n=0;n<rows.Length;n++){var row=rows[n];row.Id=ids[n];row.TenantId=f.Tenant;row.CompanyId=n==9?Guid.Empty:f.Company;row.GenerationId=f.Generation;row.Version=5;row.IsActive=false;f.Db.Add(row);}
  await f.SeedBusiness();var writer=new ReferenceWriter(f.Store,f.Accounting,f.Execution);
  foreach(var kind in new[]{ProjectionImportKind.AuthoritativeFrozen,ProjectionImportKind.DerivedReconciliation})
  {
   foreach(var row in rows)row.IsActive=false;await f.Db.SaveChangesAsync();
   var facts=Facts(f,ids);
   for(var n=0;n<facts.Length;n++)
   {
    var message=facts[n];f.Execution.Current=Sealed(f,message,rows[n].CompanyId,kind);
    await Apply(writer,f,message);await Apply(writer,f,message); // the genuine event is still exactly once.
    Assert.True(rows[n].IsActive);Assert.Equal(5,rows[n].Version);
   }
   Assert.True(((AccountProjection)rows[0]).IsPostingAllowed);Assert.Equal("canonical",((AccountProjection)rows[0]).Code);Assert.Equal("Purchased",((PartProjection)rows[1]).ItemType);Assert.Equal("Approved",((CostingProjection)rows[7]).Status);Assert.Equal("Increase",((AdjustmentTypeProjection)rows[8]).Direction);
  }
  Assert.Equal(20,await f.Db.Set<HandlerReceipt>().CountAsync());Assert.All(await f.Db.Set<HandlerReceipt>().ToArrayAsync(),x=>Assert.Equal(f.Generation,x.GenerationId));
  await f.AssertBusinessUnchanged();
 }

 [Fact] public async Task AccountEligibilityRejectsWrongHashOwnerEventAndOtherProvenanceBindingsWhilePlainShadowAndLiveStayMonotonic()
 {
  await using var f=await Fixture.Create();var id=Guid.NewGuid();var row=new AccountProjection{Id=id,TenantId=f.Tenant,CompanyId=f.Company,GenerationId=f.Generation,Version=5,Code="stored",IsActive=false,IsPostingAllowed=false};f.Db.Add(row);await f.SeedBusiness();
  var handler=new AccountReferenceHandler(new ReferenceWriter(f.Store,f.Accounting,f.Execution));
  var mutations=new Func<ProjectionExecutionScope,ProjectionExecutionScope>[]
  {
   s=>s with{Import=null},s=>s with{Owner="Other"},s=>s with{TenantId=Guid.NewGuid()},s=>s with{CompanyId=Guid.NewGuid()},s=>s with{Kind=ProjectionExecutionKind.CurrentEvent},s=>s with{OperationId=Guid.Empty},s=>s with{ClaimNumber=0},s=>s with{AllCompanies=true},
   s=>s with{Import=s.Import! with{CanonicalPayloadHash=new string('0',64)}},s=>s with{Import=s.Import! with{FactEventId=Guid.NewGuid()}},s=>s with{Import=s.Import! with{SourceOwner="Other"}},s=>s with{Import=s.Import! with{ContractName=typeof(BootstrapReferenceChangedV1).FullName!}},s=>s with{Import=s.Import! with{ExportId=Guid.Empty}},s=>s with{Import=s.Import! with{FactOrdinal=-1}}
  };
  foreach(var mutation in mutations)
  {
   var message=Account(f,id);f.Execution.Current=mutation(Sealed(f,message,f.Company,ProjectionImportKind.DerivedReconciliation));await handler.HandleAsync(message);Assert.Equal("stored",row.Code);Assert.False(row.IsPostingAllowed);
  }
  var actual=Account(f,id);var differentPayload=actual with{Code="hash-bound-other-payload"};f.Execution.Current=Sealed(f,differentPayload,f.Company,ProjectionImportKind.AuthoritativeFrozen);await handler.HandleAsync(actual);Assert.Equal("stored",row.Code);
  var derived=Account(f,id);f.Execution.Current=Sealed(f,derived,f.Company,ProjectionImportKind.DerivedReconciliation);await handler.HandleAsync(derived);Assert.True(row.IsPostingAllowed);Assert.True(row.IsActive);Assert.Equal("canonical",row.Code);
  var retirement=Account(f,id) with{IsPostingAllowed=false,IsActive=false};f.Execution.Current=Sealed(f,retirement,f.Company,ProjectionImportKind.DerivedReconciliation);await handler.HandleAsync(retirement);Assert.False(row.IsPostingAllowed);Assert.False(row.IsActive);Assert.Equal(5,row.Version);
  row.Version=9;row.Code="newer";await f.Db.SaveChangesAsync();var older=Account(f,id);f.Execution.Current=Sealed(f,older,f.Company,ProjectionImportKind.AuthoritativeFrozen);await handler.HandleAsync(older);Assert.Equal(9,row.Version);Assert.Equal("newer",row.Code);
  foreach(var kind in new[]{ProjectionExecutionKind.FrozenExport,ProjectionExecutionKind.DerivedExportReconciliation})
  {
   var message=Account(f,id);f.Execution.Current=Sealed(f,message,f.Company,ProjectionImportKind.AuthoritativeFrozen) with{Kind=kind};var writes=f.Store.Writes;var receipts=await f.Db.Set<HandlerReceipt>().CountAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>handler.HandleAsync(message));Assert.Equal(writes,f.Store.Writes);Assert.Equal(receipts,await f.Db.Set<HandlerReceipt>().CountAsync());
  }
  await f.AssertBusinessUnchanged();
 }

 [Fact] public async Task RealCurrencyWriterRejectsUnsealedEqualAndSealedOlderVersionsAndRejectsReadonlyBeforeEffects()
 {
  await using var f=await Fixture.Create();var id=Guid.NewGuid();var row=new CurrencyProjection{Id=id,TenantId=f.Tenant,CompanyId=Guid.Empty,GenerationId=f.Generation,Version=5,Code="stored",IsActive=false};f.Db.Add(row);await f.SeedBusiness();var handler=new CurrencyReferenceHandler(f.Store,f.Accounting,f.Execution);
  BootstrapReferenceChangedV1 Message()=>new(){EventId=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=Guid.Empty,Id=id,Version=5,Kind="Currency",Code="EUR",Name="Euro",IsActive=true};
  foreach(var kind in new[]{ProjectionExecutionKind.CurrentEvent,ProjectionExecutionKind.StandbyReplay})
  {
   f.Execution.Current=new("Finance.ItemAccounting",f.Tenant,Guid.Empty,f.Generation,kind,Guid.NewGuid(),1);await handler.HandleAsync(Message());Assert.Equal("stored",row.Code);
  }
  var message=Message();f.Execution.Current=Sealed(f,message,Guid.Empty,ProjectionImportKind.AuthoritativeFrozen);await handler.HandleAsync(message);Assert.Equal("EUR",row.Code);Assert.True(row.IsActive);
  row.Version=7;row.Code="newer";await f.Db.SaveChangesAsync();message=Message();f.Execution.Current=Sealed(f,message,Guid.Empty,ProjectionImportKind.DerivedReconciliation);await handler.HandleAsync(message);Assert.Equal("newer",row.Code);Assert.Equal(7,row.Version);
  foreach(var kind in new[]{ProjectionExecutionKind.FrozenExport,ProjectionExecutionKind.DerivedExportReconciliation})
  {
   message=Message();f.Execution.Current=Sealed(f,message,Guid.Empty,ProjectionImportKind.AuthoritativeFrozen) with{Kind=kind};var writes=f.Store.Writes;var receipts=await f.Db.Set<HandlerReceipt>().CountAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>handler.HandleAsync(message));Assert.Equal(writes,f.Store.Writes);Assert.Equal(receipts,await f.Db.Set<HandlerReceipt>().CountAsync());
  }
  await f.AssertBusinessUnchanged();
 }

 static ProjectionExecutionScope Sealed(Fixture f,IIntegrationEvent actual,Guid company,ProjectionImportKind kind)
 {
  var type=actual.GetType();var source=type.Assembly.GetName().Name!.Replace(".Contracts","");var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(actual,type)));
  return new("Finance.ItemAccounting",f.Tenant,company,f.Generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1,Import:new(Guid.NewGuid(),source,0,actual.EventId,type.FullName!,hash,kind));
 }
 static AccountReferenceChangedV1 Account(Fixture f,Guid id)=>new(){EventId=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,Id=id,Version=5,Code="canonical",Name="Account",IsActive=true,IsPostingAllowed=true,AllowedRoles=["PurchaseExpense"]};
 static IIntegrationEvent[] Facts(Fixture f,Guid[] ids)=>
 [
  Account(f,ids[0]),
  new PartChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[1],Version=5,PartNumber="PART",Name="Part",ItemType="Purchased",ProductType="NonStock",SetupStatus="Active",LifecycleStatus="Active",RevisionControl="None",SerialTracking="None",LotTracking="None",IsActive=true},
  new ItemGroupChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[2],Version=5,Code="GROUP",Name="Group",IsActive=true},
  new ProductFamilyChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[3],Version=5,Code="FAMILY",Name="Family",IsActive=true},
  new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,Id=ids[4],Version=5,Kind="Company",Code="COMPANY",Name="Company",IsActive=true,CurrencyId=ids[9]},
  new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,Id=ids[5],Version=5,Kind="Warehouse",Code="WH",Name="Warehouse",IsActive=true,SiteId=Guid.NewGuid()},
  new DimensionReferenceChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[6],Version=5,Kind="CostCenter",Code="DIM",Name="Dimension",IsActive=true,IsDeleted=false},
  new CostingPolicyChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[7],Version=5,PartId=ids[1],PartSourceVersion=5,PolicyId=ids[7],PolicyVersion=5,CostingMethod="AverageCosting",CurrencyId=ids[9],Status="Approved",IsActive=true,EffectiveFrom=new(2025,1,1)},
  new CostAdjustmentTypeChangedV1{TenantId=f.Tenant,CompanyId=f.Company,Id=ids[8],Version=5,Code="ADJ",Name="Adjustment",Direction="Increase",AllowManualAdjustment=true,IsActive=true},
  new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=Guid.Empty,Id=ids[9],Version=5,Kind="Currency",Code="EUR",Name="Euro",IsActive=true}
 ];
 static Task Apply(ReferenceWriter writer,Fixture f,IIntegrationEvent message)=>message switch
 {
  AccountReferenceChangedV1 m=>new AccountReferenceHandler(writer).HandleAsync(m),PartChangedV1 m=>new PartReferenceHandler(writer).HandleAsync(m),ItemGroupChangedV1 m=>new ItemGroupReferenceHandler(writer).HandleAsync(m),ProductFamilyChangedV1 m=>new ProductFamilyReferenceHandler(writer).HandleAsync(m),ScopeReferenceChangedV1 m=>new ScopeReferenceHandler(writer).HandleAsync(m),InventoryReferenceChangedV1 m=>new WarehouseReferenceHandler(writer).HandleAsync(m),DimensionReferenceChangedV1 m=>new DimensionReferenceHandler(writer).HandleAsync(m),CostingPolicyChangedV1 m=>new CostingPolicyReferenceHandler(writer).HandleAsync(m),CostAdjustmentTypeChangedV1 m=>new AdjustmentTypeReferenceHandler(writer).HandleAsync(m),BootstrapReferenceChangedV1 m=>new CurrencyReferenceHandler(f.Store,f.Accounting,f.Execution).HandleAsync(m),_=>throw new InvalidOperationException()
 };
 sealed class Execution:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
 sealed class Outgoing{public Guid Id{get;set;}public string Payload{get;set;}="";}
 sealed class Db(DbContextOptions<Db> options):DbContext(options){protected override void OnModelCreating(ModelBuilder model){model.AddItemAccountingSetupEntities();model.Entity<Outgoing>().HasKey(x=>x.Id);}}
 sealed class Store(Db db):IModuleStore<FinanceItemAccountingModule>
 {
  public int Writes{get;private set;}public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T row)where T:class=>db.Add(row);public void Remove<T>(T row)where T:class=>db.Remove(row);public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){db.Add(new Outgoing{Id=message.EventId,Payload=message.GetType().Name});return Task.CompletedTask;}
  public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;await using var tx=await db.Database.BeginTransactionAsync(ct);var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Guid Tenant{get;}=Guid.NewGuid();public Guid Company{get;}=Guid.NewGuid();public Guid Generation{get;}=Guid.NewGuid();public Execution Execution{get;}=new();public Db Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public AccountingService Accounting{get;private set;}=null!;SqliteConnection connection=null!;
  public static async Task<Fixture> Create(){var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(f.connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);f.Accounting=new(f.Store,f.Execution);return f;}
  readonly Dictionary<Type,object> businessBefore=[];
  public async Task SeedBusiness()
  {
   foreach(var type in new[]{typeof(PostingProfile),typeof(PostingGroup),typeof(AssignmentScopeGuard),typeof(AccountingAssignment),typeof(AdjustmentPostingPolicy),typeof(ResolutionSnapshot)})
   {
    var row=(SetupEntity)Activator.CreateInstance(type)!;row.Id=Guid.NewGuid();row.TenantId=Tenant;row.CompanyId=Company;row.Version=19;row.CreatedAt=new(2026,1,1,0,0,0,TimeSpan.Zero);row.ModifiedAt=row.CreatedAt;if(row is ResolutionSnapshot snapshot){snapshot.PartId=Guid.NewGuid();snapshot.ResultJson="unchanged-cache";}Db.Add(row);
   }
   Db.Add(new Outgoing{Id=Guid.NewGuid(),Payload="unchanged-outgoing"});await Db.SaveChangesAsync();
   foreach(var entry in Db.ChangeTracker.Entries().Where(x=>x.Entity is SetupEntity and not ProjectionEntity))businessBefore.Add(entry.Entity.GetType(),entry.CurrentValues.ToObject());
  }
  public async Task AssertBusinessUnchanged()
  {
   foreach(var entry in Db.ChangeTracker.Entries().Where(x=>x.Entity is SetupEntity and not ProjectionEntity))
   {
    var row=(SetupEntity)entry.Entity;Assert.Equal(19,row.Version);Assert.Equal(new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero),row.ModifiedAt);Assert.Equal(EntityState.Unchanged,entry.State);
    foreach(var property in entry.Metadata.GetProperties())Assert.Equal(property.PropertyInfo!.GetValue(businessBefore[row.GetType()]),entry.Property(property.Name).CurrentValue);
   }
   Assert.Equal(1,await Db.Set<ResolutionSnapshot>().CountAsync());Assert.Equal("unchanged-cache",(await Db.Set<ResolutionSnapshot>().SingleAsync()).ResultJson);Assert.Equal("unchanged-outgoing",(await Db.Set<Outgoing>().SingleAsync()).Payload);
  }
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
