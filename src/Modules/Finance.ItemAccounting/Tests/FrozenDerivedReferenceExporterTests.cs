using System.Data.Common;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OberstoneERP.Modules.Finance.ItemAccounting;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.Finance;

public sealed class FrozenDerivedReferenceExporterTests
{
 [Fact] public void InterfaceDispatchDeclaresExactImmutableForeignReadDependenciesWithoutQuerying()
 {
  var concrete=new ItemAccountingFrozenDerivedReferenceExporter(null!,null!,null!);IFrozenDerivedReferenceExporter exporter=concrete;
  var dependencies=exporter.ReadDependencies;
  Assert.Same(concrete.ReadDependencies,dependencies);Assert.Same(dependencies,exporter.ReadDependencies);
  Assert.Equal(new[]
  {
   new FrozenProjectionReadDependency("Inventory.Items","OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Inventory.Items","OberstoneERP.Modules.Inventory.Items.Contracts.ItemGroupChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Inventory.Items","OberstoneERP.Modules.Inventory.Items.Contracts.ProductFamilyChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Finance.Common","OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Finance.Common","OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Inventory.Common","OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Inventory.Costing","OberstoneERP.Modules.Inventory.Costing.Contracts.CostingPolicyChangedV1",ProjectionImportKind.AuthoritativeFrozen),
   new FrozenProjectionReadDependency("Finance.ChartOfAccounts","OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts.AccountReferenceChangedV1",ProjectionImportKind.DerivedReconciliation),
   new FrozenProjectionReadDependency("Finance.Controlling","OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1",ProjectionImportKind.DerivedReconciliation)
  },dependencies.ToArray());
  var collection=Assert.IsAssignableFrom<ICollection<FrozenProjectionReadDependency>>(dependencies);Assert.True(collection.IsReadOnly);
  Assert.Throws<NotSupportedException>(()=>collection.Clear());Assert.Equal(9,dependencies.Count);
 }

 [Fact] public async Task RecomputesNewGenerationAcrossCompaniesUsingOnlyGenuineLatestSequenceMetadataAndPreservesAllHistory()
 {
  await using var f=await Fixture.Create();var partId=Guid.NewGuid();
  foreach(var company in new[]{f.Company,Guid.NewGuid()})await f.SeedReady(company,partId);
  f.Db.ChangeTracker.Clear();f.Sql.Commands.Clear();var writer=new Writer();await f.Exporter.ExportAsync(f.Request with{ChunkSize=1},writer,default);
  Assert.Equal(2,writer.Facts.Count);Assert.Equal(2,writer.Facts.Select(x=>x.Key).Distinct().Count());
  Assert.All(writer.Facts,x=>
  {
   var fact=Assert.IsType<PartAccountingReadinessChangedV1>(x.Fact);Assert.True(fact.IsReady);Assert.Empty(fact.IssueCodes);Assert.Equal(Guid.Empty,fact.EventId);Assert.Equal(41,fact.Version);Assert.Equal(41,x.Version);Assert.Equal(f.Stamp,fact.Timestamp);
   Assert.Equal(11,fact.PartSourceVersion);Assert.Equal(11,fact.PartTypeSourceVersion);Assert.Equal(17,fact.CompanySourceVersion);Assert.Equal(19,fact.BaseCurrencySourceVersion);Assert.Equal("Purchased",fact.ItemType);Assert.Equal("NonStock",fact.ProductType);Assert.Equal(new[]{"PurchaseExpense"},fact.RequiredRoles);Assert.Equal(f.Date,fact.EffectiveDate);Assert.Null(fact.SiteId);Assert.Null(fact.WarehouseId);
  });
  var metadataSql=f.Sql.Commands.Where(x=>x.Contains("FinanceItemResolutionSnapshots",StringComparison.Ordinal)).ToArray();Assert.NotEmpty(metadataSql);
  Assert.All(metadataSql,sql=>{Assert.DoesNotContain("\"ResultJson\"",sql);Assert.DoesNotContain("\"IsReady\"",sql);Assert.DoesNotContain("\"PartSourceVersion\"",sql);});
  Assert.Empty(f.Db.ChangeTracker.Entries());Assert.Equal(4,await f.Db.Set<ResolutionSnapshot>().CountAsync());Assert.All(await f.Db.Set<ResolutionSnapshot>().ToListAsync(),x=>Assert.Equal("not-json-never-read",x.ResultJson));
  Assert.All(await f.Db.Set<PostingProfile>().ToListAsync(),x=>Assert.Equal(7,x.Version));Assert.All(await f.Db.Set<AccountingAssignment>().ToListAsync(),x=>Assert.Equal(9,x.Version));Assert.Equal(0,await f.Db.Set<HandlerReceipt>().CountAsync());
  var replay=new Writer();await f.Exporter.ExportAsync(f.Request with{ChunkSize=100},replay,default);Assert.Equal(writer.Facts.Select(x=>x.Key),replay.Facts.Select(x=>x.Key));
 }

 [Fact] public async Task MissingOrInvalidGenuineOwnerSequenceFailsClosedInsteadOfBorrowingForeignVersionOrInventingCounter()
 {
  await using var f=await Fixture.Create();var partId=Guid.NewGuid();f.Db.Add(new PartProjection{Id=partId,TenantId=f.Tenant,CompanyId=f.Company,GenerationId=f.Request.GenerationId,Version=500,IsActive=true});await f.Db.SaveChangesAsync();
  var writer=new Writer();var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Contains("FrozenSourceUnknown",error.Message);Assert.Empty(writer.Facts);
  var metadata=new ResolutionSnapshot{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,PartId=partId,Version=0,EffectiveDate=f.Date,CreatedAt=f.Stamp,ModifiedAt=f.Stamp,IsReady=true,ResultJson="cached-ready"};f.Db.Add(metadata);await f.Db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
  metadata.Version=31;metadata.ModifiedAt=f.Stamp.ToOffset(TimeSpan.FromHours(2));await f.Db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
  metadata.ModifiedAt=f.Stamp;metadata.EffectiveDate=default;await f.Db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
 }

 [Fact] public async Task OwnedSequenceWithMissingNewForeignSubjectEmitsNotReadyRatherThanRestoringCachedReady()
 {
  await using var f=await Fixture.Create();var partId=Guid.NewGuid();f.Db.Add(new ResolutionSnapshot{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,PartId=partId,Version=23,EffectiveDate=f.Date,CreatedAt=f.Stamp,ModifiedAt=f.Stamp,IsReady=true,ResultJson="cached-ready"});await f.Db.SaveChangesAsync();var writer=new Writer();await f.Exporter.ExportAsync(f.Request,writer,default);
  var fact=Assert.IsType<PartAccountingReadinessChangedV1>(Assert.Single(writer.Facts).Fact);Assert.False(fact.IsReady);Assert.Equal(23,fact.Version);Assert.Equal(0,fact.PartSourceVersion);Assert.Contains("ReferenceNotReady",fact.IssueCodes);
 }

 [Fact] public async Task RequiresExactTenantWideReadOnlyFixedGenerationAndNeverTreatsNormalBootstrapAsExport()
 {
  await using var f=await Fixture.Create();var valid=f.Execution.Current!;
  foreach(var scope in new ProjectionExecutionScope?[]{null,valid with{Kind=ProjectionExecutionKind.CurrentEvent},valid with{Kind=ProjectionExecutionKind.StandbyReplay},valid with{Kind=ProjectionExecutionKind.FrozenExport},valid with{CompanyId=f.Company},valid with{AllCompanies=false},valid with{TenantId=Guid.NewGuid()},valid with{GenerationId=Guid.NewGuid()},valid with{OperationId=Guid.NewGuid()},valid with{ClaimNumber=2},valid with{Owner="Other"}})
  {
   f.Execution.Current=scope;await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,new Writer(),default));
  }
  f.Execution.Current=valid;
  foreach(var request in new[]{f.Request with{ExportId=Guid.Empty},f.Request with{OperationId=Guid.Empty},f.Request with{TenantId=Guid.Empty},f.Request with{GenerationId=Guid.Empty},f.Request with{ClaimNumber=0},f.Request with{ChunkSize=0},f.Request with{ChunkSize=101},f.Request with{Owner="Other"}})
   await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(request,new Writer(),default));
  Assert.Equal(0,f.Store.QueryCount);
 }

 [Fact] public async Task AuthorizedLiveCaptureProvidesGenuineSequenceAndExportNeitherAdvancesItNorRepublishes()
 {
  await using var f=await Fixture.Create();var part=Guid.NewGuid();await f.SeedReady(f.Company,part);f.Db.RemoveRange(await f.Db.Set<ResolutionSnapshot>().ToListAsync());await f.Db.SaveChangesAsync();
  f.Execution.Current=f.Execution.Current! with{Kind=ProjectionExecutionKind.CurrentEvent,CompanyId=f.Company,AllCompanies=false};f.Store.AllowLive=true;
  var accounting=new AccountingService(f.Store,f.Execution);var captured=await accounting.CaptureAsync(new SourceScope(f.Tenant,f.Company),new(f.Tenant,f.Company,part,null,null,f.Date),default);
  Assert.True(captured.IsReady);Assert.Equal(1,captured.Version);var originalAudit=captured.ModifiedAt;Assert.Equal(1,await f.Db.Set<Outgoing>().CountAsync());
  f.Store.AllowLive=false;f.Execution.Current=f.Execution.Current! with{Kind=ProjectionExecutionKind.DerivedExportReconciliation,CompanyId=Guid.Empty,AllCompanies=true};f.Db.ChangeTracker.Clear();
  var writer=new Writer();await f.Exporter.ExportAsync(f.Request,writer,default);var fact=Assert.IsType<PartAccountingReadinessChangedV1>(Assert.Single(writer.Facts).Fact);
  Assert.Equal(1,fact.Version);Assert.Equal(originalAudit,fact.Timestamp);Assert.True(fact.IsReady);Assert.Equal(1,await f.Db.Set<Outgoing>().CountAsync());Assert.Equal(1,(await f.Db.Set<ResolutionSnapshot>().SingleAsync()).Version);
 }

 sealed class SourceScope(Guid tenant,Guid company):IRequestScope {public Guid TenantId=>tenant;public Guid CompanyId=>company;public Guid UserId{get;}=Guid.NewGuid();public bool HasPermission(string permission)=>true;}
 sealed class Outgoing{public Guid Id{get;set;}}
 sealed class Writer:IFrozenReferenceWriter
 {
  public List<(IIntegrationEvent Fact,string Key,long Version)> Facts{get;}=[];
  public Task WriteAsync(IIntegrationEvent fact,string stableSourceKey,long sourceVersion,CancellationToken ct){ct.ThrowIfCancellationRequested();Facts.Add((fact,stableSourceKey,sourceVersion));return Task.CompletedTask;}
 }
 sealed class Execution:IProjectionExecutionContext{public ProjectionExecutionScope? Current{get;set;}}
 sealed class Sql:DbCommandInterceptor
 {
  public List<string> Commands{get;}=[];
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default){Commands.Add(command.CommandText);return ValueTask.FromResult(result);}
 }
 sealed class Db(DbContextOptions<Db> options):DbContext(options){protected override void OnModelCreating(ModelBuilder model){model.AddItemAccountingSetupEntities();model.Entity<Outgoing>().HasKey(x=>x.Id);}}
 sealed class Store(Db db):IModuleStore<FinanceItemAccountingModule>
 {
  public bool AllowLive{get;set;}public int QueryCount{get;private set;}public IQueryable<T> Query<T>()where T:class{QueryCount++;return db.Set<T>();}
  public void Add<T>(T row)where T:class{if(!AllowLive)throw new InvalidOperationException("Export mutation forbidden.");db.Add(row);}
  public void Remove<T>(T row)where T:class=>throw new InvalidOperationException("Export mutation forbidden.");
  public Task SaveChangesAsync(CancellationToken ct=default){if(!AllowLive)throw new InvalidOperationException("Export save forbidden.");return db.SaveChangesAsync(ct);}
  public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){if(!AllowLive)throw new InvalidOperationException("Export outgoing forbidden.");db.Add(new Outgoing{Id=message.EventId});return Task.CompletedTask;}
  public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)=>throw new InvalidOperationException("Export write transaction forbidden.");
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Guid Tenant{get;}=Guid.NewGuid();public Guid Company{get;}=Guid.NewGuid();public DateTimeOffset Stamp{get;}=new(2026,6,1,12,30,0,TimeSpan.Zero);public DateOnly Date{get;}=new(2026,6,1);public Execution Execution{get;}=new();public Sql Sql{get;}=new();public Db Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public ItemAccountingFrozenDerivedReferenceExporter Exporter{get;private set;}=null!;public FrozenExportRequest Request{get;private set;}=null!;SqliteConnection connection=null!;
  public static async Task<Fixture> Create(){var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(f.connection).AddInterceptors(f.Sql).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);f.Request=new(Guid.NewGuid(),Guid.NewGuid(),f.Tenant,"Finance.ItemAccounting",Guid.NewGuid(),1);f.Execution.Current=new("Finance.ItemAccounting",f.Tenant,Guid.Empty,f.Request.GenerationId,ProjectionExecutionKind.DerivedExportReconciliation,f.Request.OperationId,1,AllCompanies:true);f.Exporter=new(f.Store,new AccountingService(f.Store,f.Execution),f.Execution);return f;}
  public async Task SeedReady(Guid company,Guid partId)
  {
   var currencyId=Guid.NewGuid();var accountId=Guid.NewGuid();var profileId=Guid.NewGuid();var generation=Request.GenerationId;
   Db.Add(new CurrencyProjection{Id=currencyId,TenantId=Tenant,CompanyId=Guid.Empty,GenerationId=generation,Version=19,IsActive=true});
   Db.Add(new ScopeProjection{Id=company,TenantId=Tenant,CompanyId=company,GenerationId=generation,Version=17,Kind="Company",CurrencyId=currencyId,IsActive=true});
   Db.Add(new PartProjection{Id=partId,TenantId=Tenant,CompanyId=company,GenerationId=generation,Version=11,ItemType="Purchased",ProductType="NonStock",IsPurchasable=true,IsActive=true,ClassificationKnown=true});
   Db.Add(new AccountProjection{Id=accountId,TenantId=Tenant,CompanyId=company,GenerationId=generation,Version=13,IsActive=true,IsPostingAllowed=true,CurrencyId=currencyId,AllowedRolesJson=JsonSerializer.Serialize(new[]{"PurchaseExpense"})});
   Db.Add(new PostingProfile{Id=profileId,TenantId=Tenant,CompanyId=company,Version=7,Code="PROFILE",Name="Profile",FamilyId=profileId,IsActive=true,IsReleased=true,MappingsJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.PurchaseExpense,MappingMode.Override,accountId,13)})});
   Db.Add(new AccountingAssignment{Id=Guid.NewGuid(),TenantId=Tenant,CompanyId=company,Version=9,TargetKind=AssignmentTarget.Company,TargetId=company,ProfileId=profileId,ProfileVersion=7,EffectiveFrom=Date.AddDays(-1),IsActive=true});
   Db.Add(new PartProjection{Id=partId,TenantId=Tenant,CompanyId=company,Version=999,GenerationId=ProjectionGenerations.Legacy,IsActive=false});
   foreach(var version in new long[]{30,41})Db.Add(new ResolutionSnapshot{Id=Guid.NewGuid(),TenantId=Tenant,CompanyId=company,PartId=partId,Version=version,EffectiveDate=Date,CreatedAt=Stamp,ModifiedAt=Stamp,IsReady=false,PartSourceVersion=999,ResultJson="not-json-never-read"});
   await Db.SaveChangesAsync();
  }
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
