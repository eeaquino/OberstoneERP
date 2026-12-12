using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

public sealed class CanonicalEvidenceTests
{
 [Fact] public async Task AllTenRealShadowHandlersMatchIndependentTypedMappingAcrossCompaniesAndSealedDerivedThenBoundedDelta()
 {
  await using var f=await Fixture.Create();var ids=Enumerable.Range(0,10).Select(_=>Guid.NewGuid()).ToArray();
  foreach(var company in new[]{f.Company,Guid.NewGuid()})foreach(var fact in Facts(f,company,ids))f.Facts.Add(fact,ProjectionFactOrigin.AuthoritativeFrozen);
  var account=(AccountReferenceChangedV1)f.Facts.Entries[0].Fact;
  f.Facts.Add(account with{EventId=Guid.NewGuid(),IsPostingAllowed=false,AllowedRoles=["InventoryAsset"],RequiresCostCenter=true},ProjectionFactOrigin.DerivedFrozen);
  f.Facts.Add(account with{EventId=Guid.NewGuid(),Version=6,Code="DELTA",Timestamp=f.Stamp.AddMinutes(1)},ProjectionFactOrigin.PostFreezeDelta,21);
  f.Facts.Add(account with{EventId=Guid.NewGuid(),Version=4,Code="IGNORED-OLDER",Timestamp=f.Stamp.AddMinutes(2)},ProjectionFactOrigin.PostFreezeDelta,22);
  f.Facts.Add(new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Version=1,Kind="Uom",Code="EA",Name="Each",IsActive=true},ProjectionFactOrigin.AuthoritativeFrozen);
  await f.ApplyAll();var expected=await f.Expected.BuildAsync(f.Dataset);f.Store.Reads.Clear();f.EnterActual();var actual=await f.Actual.ReadAsync(f.Dataset.Binding);
  Assert.Equal(expected,actual);Assert.Equal(19,expected.RowCount);Assert.NotEqual(f.Facts.Entries.Count,expected.RowCount);Assert.Equal(8,f.Store.Reads.Distinct().Count());Assert.DoesNotContain(typeof(ResolutionSnapshot),f.Store.Reads);Assert.DoesNotContain(typeof(HandlerReceipt),f.Store.Reads);
  var stored=await f.Db.Set<AccountProjection>().SingleAsync(x=>x.CompanyId==f.Company);Assert.Equal("DELTA",stored.Code);Assert.Equal(6,stored.Version);Assert.Equal(f.Stamp.AddMinutes(1),stored.ModifiedAt);
  f.Store.DenyReads=true;Assert.Equal(expected,await f.Expected.BuildAsync(f.Dataset));f.Store.DenyReads=false;await f.AssertBusiness();
 }

 [Fact] public async Task SealedDerivedEqualEligibilitySupersedesAuthWhileLowerDifferentFacetAlwaysStaysIgnored()
 {
  await using var f=await Fixture.Create();var ids=Enumerable.Range(0,10).Select(_=>Guid.NewGuid()).ToArray();foreach(var fact in Facts(f,f.Company,ids))f.Facts.Add(fact,ProjectionFactOrigin.AuthoritativeFrozen);
  var original=await f.Expected.BuildAsync(f.Dataset);var account=(AccountReferenceChangedV1)f.Facts.Entries[0].Fact;f.Facts.Add(account with{EventId=Guid.NewGuid(),IsPostingAllowed=false,AllowedRoles=["InventoryAdjustmentLoss"],RequiresCostCenter=true},ProjectionFactOrigin.DerivedFrozen);
  var dimension=(DimensionReferenceChangedV1)f.Facts.Entries.Single(x=>x.Fact is DimensionReferenceChangedV1).Fact;f.Facts.Add(dimension with{EventId=Guid.NewGuid(),Version=4,Kind="ProfitCenter",Code="IGNORED"},ProjectionFactOrigin.DerivedFrozen);
  await f.ApplyAll();var expected=await f.Expected.BuildAsync(f.Dataset);Assert.Equal(original.RowCount,expected.RowCount);Assert.NotEqual(original.Digest,expected.Digest);f.EnterActual();Assert.Equal(expected,await f.Actual.ReadAsync(f.Dataset.Binding));
  Assert.False((await f.Db.Set<AccountProjection>().SingleAsync()).IsPostingAllowed);Assert.Equal("CostCenter",(await f.Db.Set<DimensionProjection>().SingleAsync()).Kind);await f.AssertBusiness();
 }

 [Fact] public async Task EveryStoredCodeClockActivityJsonFacetDropAndExtraCorruptionChangesActualWithoutChangingIndependentExpected()
 {
  await using var f=await Fixture.Create();var ids=Enumerable.Range(0,10).Select(_=>Guid.NewGuid()).ToArray();foreach(var fact in Facts(f,f.Company,ids))f.Facts.Add(fact,ProjectionFactOrigin.AuthoritativeFrozen);await f.ApplyAll();var expected=await f.Expected.BuildAsync(f.Dataset);f.EnterActual();Assert.Equal(expected,await f.Actual.ReadAsync(f.Dataset.Binding));
  var account=await f.Db.Set<AccountProjection>().SingleAsync();var originalCode=account.Code;account.Code="CORRUPT";await Different();account.Code=originalCode;
  account.Version++;await Different();account.Version--;
  account.IsActive=false;await Different();account.IsActive=true;
  var json=account.AllowedRolesJson;account.AllowedRolesJson="not-json";await Different();account.AllowedRolesJson=json;
  var audit=account.ModifiedAt;account.ModifiedAt=audit.AddSeconds(1);await Different();account.ModifiedAt=audit;
  var dimension=await f.Db.Set<DimensionProjection>().SingleAsync();dimension.Kind="ProfitCenter";await Different();dimension.Kind="CostCenter";
  var scope=await f.Db.Set<ScopeProjection>().SingleAsync(x=>x.Kind=="Warehouse");var parent=scope.ParentId;scope.ParentId=Guid.NewGuid();await Different();scope.ParentId=parent;
  var costing=await f.Db.Set<CostingProjection>().SingleAsync();costing.Status="Draft";await Different();costing.Status="Approved";
  f.Db.Remove(account);await f.Db.SaveChangesAsync();var dropped=await f.Actual.ReadAsync(f.Dataset.Binding);Assert.Equal(expected.RowCount-1,dropped.RowCount);Assert.NotEqual(expected.Digest,dropped.Digest);f.Db.Add(account);await f.Db.SaveChangesAsync();
  var extra=new CurrencyProjection{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=Guid.Empty,GenerationId=f.Dataset.Binding.GenerationId,Version=1,ModifiedAt=f.Stamp,Code="EXTRA",IsActive=true};f.Db.Add(extra);await f.Db.SaveChangesAsync();var added=await f.Actual.ReadAsync(f.Dataset.Binding);Assert.Equal(expected.RowCount+1,added.RowCount);Assert.NotEqual(expected.Digest,added.Digest);f.Db.Remove(extra);await f.Db.SaveChangesAsync();
  account.ObservedAt=DateTimeOffset.UtcNow.AddDays(99);account.CreatedAt=DateTimeOffset.UtcNow;account.ModifiedBy=Guid.NewGuid();await f.Db.SaveChangesAsync();Assert.Equal(expected,await f.Actual.ReadAsync(f.Dataset.Binding));await f.AssertBusiness();
  async Task Different(){await f.Db.SaveChangesAsync();Assert.NotEqual(expected.Digest,(await f.Actual.ReadAsync(f.Dataset.Binding)).Digest);Assert.Equal(expected,await f.Expected.BuildAsync(f.Dataset));}
 }

 [Fact] public async Task IndependentBuilderRejectsOpenAliasesUnsealedBadHashUnorderedPhasesAndUnboundedOrConflictingDelta()
 {
  await using var f=await Fixture.Create();var account=Account(f,f.Company,Guid.NewGuid());f.Facts.Add(account,ProjectionFactOrigin.AuthoritativeFrozen);var entry=f.Facts.Entries.Single();
  var badEntries=new[]
  {
   entry with{SourceAlias="ForeignAlias"},entry with{SealId=Guid.Empty},entry with{PayloadDigest=new string('0',64)},entry with{Position=-1},entry with{Origin=(ProjectionFactOrigin)99},
   entry with{Origin=ProjectionFactOrigin.PostFreezeDelta,SealId=Guid.Empty,Position=20},entry with{Origin=ProjectionFactOrigin.PostFreezeDelta,SealId=Guid.Empty,Position=31},entry with{Origin=ProjectionFactOrigin.PostFreezeDelta,Position=21}
  };
  foreach(var invalid in badEntries){f.Facts.Entries.Clear();f.Facts.Entries.Add(invalid);await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));}
  f.Facts.Entries.Clear();f.Facts.Entries.Add(entry);f.Facts.Entries.Add(entry with{Position=entry.Position});await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));
  f.Facts.Entries.Clear();f.Facts.Add(account,ProjectionFactOrigin.DerivedFrozen);f.Facts.Add(account,ProjectionFactOrigin.AuthoritativeFrozen);await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));
  f.Facts.Entries.Clear();f.Facts.Add(account,ProjectionFactOrigin.AuthoritativeFrozen);f.Facts.Add(account with{EventId=Guid.NewGuid(),Code="CONFLICT"},ProjectionFactOrigin.AuthoritativeFrozen);await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));
  f.Facts.Entries.Clear();f.Facts.Add(account,ProjectionFactOrigin.AuthoritativeFrozen);f.Facts.Add(account with{EventId=Guid.NewGuid(),Code="CONFLICT"},ProjectionFactOrigin.PostFreezeDelta,21);await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));
  await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset with{Sources=f.Dataset.Sources.Take(9).ToArray()}));await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset with{BatchSize=101}));
  var invalidSource=account with{TenantId=Guid.NewGuid()};f.Facts.Entries.Clear();f.Facts.Add(invalidSource,ProjectionFactOrigin.AuthoritativeFrozen);await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Expected.BuildAsync(f.Dataset));Assert.Empty(f.Store.Reads);
 }

 [Fact] public async Task ActualReaderRequiresExactReadonlyNewGenerationTenantWideBindingAndCancellationBeforeIO()
 {
  await using var f=await Fixture.Create();f.EnterActual();var valid=f.Execution.Current!;
  foreach(var scope in new ProjectionExecutionScope?[]{null,valid with{Kind=ProjectionExecutionKind.CurrentEvent},valid with{Kind=ProjectionExecutionKind.StandbyReplay},valid with{Kind=ProjectionExecutionKind.FrozenExport},valid with{AllCompanies=false},valid with{CompanyId=f.Company},valid with{TenantId=Guid.NewGuid()},valid with{GenerationId=Guid.NewGuid()},valid with{OperationId=Guid.NewGuid()},valid with{ClaimNumber=2},valid with{Owner="Other"}})
  {
   f.Execution.Current=scope;await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Actual.ReadAsync(f.Dataset.Binding));
  }
  Assert.Empty(f.Store.Reads);f.Execution.Current=valid;using var cts=new CancellationTokenSource();cts.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>f.Actual.ReadAsync(f.Dataset.Binding,cts.Token));await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>f.Expected.BuildAsync(f.Dataset,cts.Token));Assert.Empty(f.Store.Reads);Assert.Equal(0,f.Facts.ReadCalls);
 }

 [Fact] public async Task ActualUsesBoundedHundredRowKeysetAndExcludesOldGenerationOtherTenantAndOwnBusinessData()
 {
  await using var f=await Fixture.Create();for(var n=0;n<105;n++)f.Facts.Add(Account(f,f.Company,Guid.NewGuid()) with{Code=$"A{n:D3}"},ProjectionFactOrigin.AuthoritativeFrozen);await f.ApplyAll();
  f.Db.Add(new AccountProjection{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,GenerationId=ProjectionGenerations.Legacy,Version=999,ModifiedAt=f.Stamp,Code="OLD"});f.Db.Add(new AccountProjection{Id=Guid.NewGuid(),TenantId=Guid.NewGuid(),CompanyId=f.Company,GenerationId=f.Dataset.Binding.GenerationId,Version=999,ModifiedAt=f.Stamp,Code="OTHER-TENANT"});await f.Db.SaveChangesAsync();
  var expected=await f.Expected.BuildAsync(f.Dataset with{BatchSize=100});f.Store.Reads.Clear();f.EnterActual();var actual=await f.Actual.ReadAsync(f.Dataset.Binding);Assert.Equal(expected,actual);Assert.Equal(105,actual.RowCount);Assert.Equal(2,f.Store.Reads.Count(x=>x==typeof(AccountProjection)));await f.AssertBusiness();
 }

 [Fact] public void RegistersOnlyExpectedAndActualEvidenceReadersWithoutFabricatedProgressOrVerifier()
 {
  var services=new ServiceCollection().AddItemAccountingSetup();Assert.Equal(typeof(ItemAccountingExpectedProjectionBuilder),Assert.Single(services,x=>x.ServiceType==typeof(IOwnerExpectedProjectionBuilder)).ImplementationType);Assert.Equal(typeof(ItemAccountingActualProjectionReader),Assert.Single(services,x=>x.ServiceType==typeof(IOwnerActualProjectionReader)).ImplementationType);Assert.DoesNotContain(services,x=>x.ServiceType==typeof(IProjectionProgressEvidenceReader) || x.ServiceType==typeof(IProjectionGenerationVerifier));
  Assert.Equal(typeof(IFrozenProjectionFactReader),Assert.Single(typeof(ItemAccountingExpectedProjectionBuilder).GetConstructors()).GetParameters().Single().ParameterType);
 }

 static AccountReferenceChangedV1 Account(Fixture f,Guid company,Guid id)=>new(){EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=id,Version=5,Code="ACCOUNT",Name="Account",IsActive=true,IsPostingAllowed=true,IsControlAccount=false,CurrencyId=f.Currency,RequiresProfitCenter=true,OpenedDate=new(2024,1,1),ClosedDate=new(2030,1,1),AllowedRoles=["PurchaseExpense","InventoryAsset"]};
 static IIntegrationEvent[] Facts(Fixture f,Guid company,Guid[] ids)=>
 [
  Account(f,company,ids[0]),
  new PartChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[1],Version=5,PartNumber="P",Name="Part",ItemType="Purchased",ProductType="Stock",SetupStatus="Active",LifecycleStatus="PhaseOut",RevisionControl="None",SerialTracking="None",LotTracking="None",ItemGroupId=ids[2],ProductFamilyId=ids[3],IsActive=true},
  new ItemGroupChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[2],Version=5,Code="GROUP",Name="Group",ParentItemGroupId=Guid.NewGuid(),IsActive=true},
  new ProductFamilyChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[3],Version=5,Code="FAMILY",Name="Family",IsActive=true},
  new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=company,Version=5,Kind="Company",Code="CO",Name="Company",CurrencyId=f.Currency,IsActive=true},
  new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[5],Version=5,Kind="Warehouse",Code="WH",Name="Warehouse",SiteId=Guid.NewGuid(),IsActive=true},
  new DimensionReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[6],Version=5,Kind="CostCenter",Code="DIM",Name="Dimension",ParentId=Guid.NewGuid(),EffectiveFrom=new(2024,1,1),EffectiveTo=new(2030,1,1),IsActive=true,IsDeleted=false},
  new CostingPolicyChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[7],Version=5,PartId=ids[1],PartSourceVersion=5,PolicyId=ids[7],PolicyVersion=5,CostingMethod="AverageCosting",CurrencyId=f.Currency,Status="Approved",SiteId=Guid.NewGuid(),WarehouseId=ids[5],EffectiveFrom=new(2024,1,1),EffectiveTo=new(2030,1,1),IsActive=true},
  new CostAdjustmentTypeChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=company,Id=ids[8],Version=5,Code="ADJ",Name="Adjustment",Direction="Decrease",RequiresApproval=true,RequiresReason=true,AllowCycleCount=true,AllowPhysicalInventory=true,IsActive=true},
  new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=f.Stamp,TenantId=f.Tenant,CompanyId=Guid.Empty,Id=f.Currency,Version=5,Kind="Currency",Code="EUR",Name="Euro",IsActive=true}
 ];
 sealed record Entry(IIntegrationEvent Fact,ProjectionFactOrigin Origin,long Position,string SourceAlias,Guid SealId,string PayloadDigest);
 sealed class FactReader:IFrozenProjectionFactReader
 {
  public List<Entry> Entries{get;}=[];public int ReadCalls{get;private set;}
  public void Add(IIntegrationEvent fact,ProjectionFactOrigin origin,long? position=null)
  {
   var alias=ItemAccountingExpectedProjectionBuilder.Sources.Single(x=>x.ContractName==fact.GetType().FullName).SourceAlias;var ordinal=position??Entries.LongCount(x=>x.SourceAlias==alias && x.Origin==origin);Entries.Add(new(fact,origin,ordinal,alias,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid(),Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact,fact.GetType())))));
  }
  public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[EnumeratorCancellation]CancellationToken ct=default)where T:class
  {
   ReadCalls++;var n=0;foreach(var entry in Entries.Where(x=>x.Fact is T)){ct.ThrowIfCancellationRequested();if(++n%dataset.BatchSize==0)await Task.Yield();yield return new((T)(object)entry.Fact,entry.Origin,entry.Position,entry.SourceAlias,entry.SealId,entry.PayloadDigest);}
  }
 }
 sealed class Execution:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
 sealed class Outgoing{public Guid Id{get;set;}public string Payload{get;set;}="";}
 sealed class Db(DbContextOptions<Db> options):DbContext(options){protected override void OnModelCreating(ModelBuilder model){model.AddItemAccountingSetupEntities();model.Entity<Outgoing>().HasKey(x=>x.Id);}}
 sealed class Store(Db db):IModuleStore<FinanceItemAccountingModule>
 {
  public List<Type> Reads{get;}=[];public bool DenyReads{get;set;}public IQueryable<T> Query<T>()where T:class{if(DenyReads)throw new InvalidOperationException("No expected store reads.");Reads.Add(typeof(T));return db.Set<T>();}
  public void Add<T>(T row)where T:class=>db.Add(row);public void Remove<T>(T row)where T:class=>db.Remove(row);public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default)=>throw new InvalidOperationException("Shadow outgoing forbidden.");
  public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){await using var tx=await db.Database.BeginTransactionAsync(ct);var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Guid Tenant{get;}=Guid.NewGuid();public Guid Company{get;}=Guid.NewGuid();public Guid Currency{get;}=Guid.NewGuid();public DateTimeOffset Stamp{get;}=new(2026,1,1,0,0,0,TimeSpan.Zero);public Execution Execution{get;}=new();public FactReader Facts{get;}=new();public Db Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public ProjectionFactDataset Dataset{get;private set;}=null!;public ItemAccountingExpectedProjectionBuilder Expected{get;private set;}=null!;public ItemAccountingActualProjectionReader Actual{get;private set;}=null!;SqliteConnection connection=null!;
  public static async Task<Fixture> Create()
  {
   var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(f.connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);var binding=new ProjectionDatasetBinding(Guid.NewGuid(),Guid.NewGuid(),f.Tenant,Guid.NewGuid(),new string('A',64),30,"Finance.ItemAccounting",new string('B',64),1);f.Dataset=new(binding,ItemAccountingExpectedProjectionBuilder.Sources,20);f.Expected=new(f.Facts);f.Actual=new(f.Store,f.Execution);
   f.Db.Add(new PostingProfile{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,Code="BUSINESS",Name="Untouched",Version=17,MappingsJson="not-read-by-evidence"});f.Db.Add(new ResolutionSnapshot{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,PartId=Guid.NewGuid(),Version=99,ResultJson="poisoned-cache",IsReady=true});f.Db.Add(new Outgoing{Id=Guid.NewGuid(),Payload="untouched"});await f.Db.SaveChangesAsync();return f;
  }
  public void EnterActual(){var b=Dataset.Binding;Execution.Current=new(b.ConsumerOwner,b.TenantId,Guid.Empty,b.GenerationId,ProjectionExecutionKind.DerivedExportReconciliation,b.OperationId,b.ClaimNumber,AllCompanies:true);}
  public async Task ApplyAll()
  {
   var accounting=new AccountingService(Store,Execution);var writer=new ReferenceWriter(Store,accounting,Execution);var b=Dataset.Binding;
   foreach(var entry in Facts.Entries)
   {
    var m=entry.Fact;var company=(Guid)m.GetType().GetProperty("CompanyId")!.GetValue(m)!;ProjectionImportProvenance? provenance=entry.Origin==ProjectionFactOrigin.PostFreezeDelta?null:new(entry.SealId,m.GetType().Assembly.GetName().Name!.Replace(".Contracts",""),entry.Position,m.EventId,m.GetType().FullName!,entry.PayloadDigest,entry.Origin==ProjectionFactOrigin.AuthoritativeFrozen?ProjectionImportKind.AuthoritativeFrozen:ProjectionImportKind.DerivedReconciliation);Execution.Current=new(b.ConsumerOwner,b.TenantId,company,b.GenerationId,ProjectionExecutionKind.StandbyReplay,b.OperationId,b.ClaimNumber,Import:provenance);
    await (m switch{AccountReferenceChangedV1 x=>new AccountReferenceHandler(writer).HandleAsync(x),PartChangedV1 x=>new PartReferenceHandler(writer).HandleAsync(x),ItemGroupChangedV1 x=>new ItemGroupReferenceHandler(writer).HandleAsync(x),ProductFamilyChangedV1 x=>new ProductFamilyReferenceHandler(writer).HandleAsync(x),ScopeReferenceChangedV1 x=>new ScopeReferenceHandler(writer).HandleAsync(x),InventoryReferenceChangedV1 x=>new WarehouseReferenceHandler(writer).HandleAsync(x),DimensionReferenceChangedV1 x=>new DimensionReferenceHandler(writer).HandleAsync(x),CostingPolicyChangedV1 x=>new CostingPolicyReferenceHandler(writer).HandleAsync(x),CostAdjustmentTypeChangedV1 x=>new AdjustmentTypeReferenceHandler(writer).HandleAsync(x),BootstrapReferenceChangedV1 x=>new CurrencyReferenceHandler(Store,accounting,Execution).HandleAsync(x),_=>throw new InvalidOperationException()});
   }
  }
  public async Task AssertBusiness(){Assert.Equal(17,(await Db.Set<PostingProfile>().SingleAsync()).Version);Assert.Equal("not-read-by-evidence",(await Db.Set<PostingProfile>().SingleAsync()).MappingsJson);Assert.Equal(99,(await Db.Set<ResolutionSnapshot>().SingleAsync()).Version);Assert.Equal("poisoned-cache",(await Db.Set<ResolutionSnapshot>().SingleAsync()).ResultJson);Assert.Equal("untouched",(await Db.Set<Outgoing>().SingleAsync()).Payload);}
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
