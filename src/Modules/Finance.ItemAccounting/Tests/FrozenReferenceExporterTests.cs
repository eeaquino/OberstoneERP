using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.ItemAccounting;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.Finance;

public sealed class FrozenReferenceExporterTests
{
 [Fact] public async Task CapturesAllOwnedDefinitionStatesAcrossCompaniesWithGuidKeysetPagingWithoutAnyBusinessEffects()
 {
  await using var f=await Fixture.Create();var expected=new List<SetupEntity>();
  foreach(var company in new[]{f.Company,Guid.NewGuid()})
  for(var n=0;n<5;n++)
  {
   var group=f.Row<PostingGroup>(company);group.Code=$"G{n}";group.Name=$"Group {n}";expected.Add(group);
   var profile=f.Row<PostingProfile>(company);profile.Code=$"P{n}";profile.Name="Profile";profile.FamilyId=profile.Id;profile.Revision=1;profile.IsReleased=n%2==0;expected.Add(profile);
   var assignment=f.Row<AccountingAssignment>(company);assignment.TargetKind=AssignmentTarget.Company;assignment.TargetId=company;assignment.EffectiveFrom=new(2025,1,1);assignment.ProfileId=profile.Id;assignment.ProfileVersion=profile.Version;expected.Add(assignment);
   var policy=f.Row<AdjustmentPostingPolicy>(company);policy.Code=$"A{n}";policy.Name="Policy";policy.FamilyId=policy.Id;policy.Revision=1;policy.AdjustmentTypeId=Guid.NewGuid();policy.RequiredTypeVersion=19;policy.CurrencyId=Guid.NewGuid();policy.RequiredCurrencyVersion=23;policy.SiteId=Guid.NewGuid();policy.EffectiveFrom=new(2025,1,1);policy.EffectiveTo=new(2030,1,1);policy.IsReleased=n%2==0;expected.Add(policy);
   foreach(var row in expected.TakeLast(4))row.IsActive=n%2!=0;
  }
  f.Db.AddRange(expected);var other=f.Row<PostingGroup>(f.Company);other.TenantId=Guid.NewGuid();other.Code="OTHER";other.Name="Other tenant";f.Db.Add(other);
  // Bad old cache and foreign facts must not be queried, even to decide definition eligibility.
  f.Db.Add(new ResolutionSnapshot{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,PartId=Guid.NewGuid(),Version=999,IsReady=true,ResultJson="invalid-json"});
  f.Db.Add(new PartProjection{Id=Guid.NewGuid(),TenantId=f.Tenant,CompanyId=f.Company,GenerationId=Guid.NewGuid(),Version=999});
  await f.Db.SaveChangesAsync();f.Db.ChangeTracker.Clear();var writer=new Writer();await f.Exporter.ExportAsync(f.Request with{ChunkSize=2},writer,default);
  Assert.Equal(40,writer.Facts.Count);Assert.Equal(40,writer.Facts.Select(x=>x.Key).Distinct().Count());Assert.Empty(f.Db.ChangeTracker.Entries());
  Assert.All(writer.Facts,x=>{Assert.Equal(Guid.Empty,x.Fact.EventId);Assert.Equal(f.Tenant,(Guid)x.Fact.GetType().GetProperty("TenantId")!.GetValue(x.Fact)!);Assert.Equal(f.Stamp,x.Fact.Timestamp);Assert.Equal(7,x.Version);Assert.Contains("/",x.Key);});
  foreach(var source in expected)
  {
   var fact=writer.Facts.Single(x=>x.Key==$"{source.GetType().Name}/{source.CompanyId:N}/{source.Id:N}").Fact;
   switch(source)
   {
    case PostingGroup row:var group=Assert.IsType<PostingGroupChangedV1>(fact);Assert.Equal(row.Code,group.Code);Assert.Equal(row.Name,group.Name);Assert.Equal(row.IsActive,group.IsActive);break;
    case PostingProfile row:var profile=Assert.IsType<PostingProfileChangedV1>(fact);Assert.Equal(row.IsReleased,profile.IsReleased);Assert.Equal(row.IsActive,profile.IsActive);break;
    case AccountingAssignment row:var assignment=Assert.IsType<AccountingAssignmentChangedV1>(fact);Assert.Equal(row.TargetKind.ToString(),assignment.TargetKind);Assert.Equal(row.TargetId,assignment.TargetId);Assert.Equal(row.IsActive,assignment.IsActive);break;
    case AdjustmentPostingPolicy row:var policy=Assert.IsType<AdjustmentPostingPolicyChangedV1>(fact);Assert.Equal(row.IsReleased,policy.IsReleased);Assert.Equal(row.IsActive,policy.IsActive);Assert.Equal(row.RequiredTypeVersion,policy.RequiredTypeVersion);Assert.Equal(row.RequiredCurrencyVersion,policy.RequiredCurrencyVersion);Assert.Equal(row.SiteId,policy.SiteId);Assert.Equal(row.EffectiveFrom,policy.EffectiveFrom);Assert.Equal(row.EffectiveTo,policy.EffectiveTo);break;
   }
  }
  Assert.Equal(4,f.Store.Queried.Distinct().Count());Assert.DoesNotContain(typeof(ResolutionSnapshot),f.Store.Queried);Assert.Equal(1,await f.Db.Set<ResolutionSnapshot>().CountAsync());
  var repeated=new Writer();await f.Exporter.ExportAsync(f.Request with{ChunkSize=1},repeated,default);Assert.Equal(writer.Facts.Select(x=>x.Key),repeated.Facts.Select(x=>x.Key));
 }

 [Fact] public async Task RejectsInvalidRequestsAndNonMatchingTrustedScopesBeforeAnySourceRead()
 {
  await using var f=await Fixture.Create();var valid=f.Request;var trusted=f.Execution.Current!;
  foreach(var request in new[]{valid with{Owner="Other"},valid with{OperationId=Guid.Empty},valid with{ExportId=Guid.Empty},valid with{TenantId=Guid.Empty},valid with{GenerationId=Guid.Empty},valid with{ClaimNumber=0},valid with{ChunkSize=0},valid with{ChunkSize=101}})
   await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(request,new Writer(),default));
  foreach(var scope in new ProjectionExecutionScope?[]{null,trusted with{Owner="Other"},trusted with{TenantId=Guid.NewGuid()},trusted with{CompanyId=f.Company},trusted with{AllCompanies=false},trusted with{Kind=ProjectionExecutionKind.CurrentEvent},trusted with{Kind=ProjectionExecutionKind.StandbyReplay},trusted with{Kind=ProjectionExecutionKind.DerivedExportReconciliation},trusted with{OperationId=Guid.NewGuid()},trusted with{GenerationId=Guid.NewGuid()},trusted with{ClaimNumber=2}})
  {
   f.Execution.Current=scope;await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(valid,new Writer(),default));
  }
  Assert.Empty(f.Store.Queried);
 }

 [Fact] public async Task UnknownSourceVersionAndNonUtcAuditCannotProduceFabricatedFacts()
 {
  await using var f=await Fixture.Create();var row=f.Row<PostingGroup>(f.Company);row.Code="G";row.Name="Group";row.Version=0;f.Db.Add(row);await f.Db.SaveChangesAsync();
  var writer=new Writer();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
  row.Version=7;row.ModifiedAt=f.Stamp.ToOffset(TimeSpan.FromHours(1));await f.Db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
  row.ModifiedAt=default;row.CreatedAt=default;await f.Db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Exporter.ExportAsync(f.Request,writer,default));Assert.Empty(writer.Facts);
 }

 [Fact] public void AuthoritativeAndDerivedExportersHaveSeparateTypedRegistrations()
 {
  var services=new ServiceCollection().AddItemAccountingSetup();var registration=Assert.Single(services,x=>x.ServiceType==typeof(IFrozenReferenceExporter));
  Assert.Equal(typeof(ItemAccountingFrozenReferenceExporter),registration.ImplementationType);Assert.Equal(typeof(ItemAccountingFrozenDerivedReferenceExporter),Assert.Single(services,x=>x.ServiceType==typeof(IFrozenDerivedReferenceExporter)).ImplementationType);
  Assert.False(typeof(IFrozenDerivedReferenceExporter).IsAssignableFrom(typeof(ItemAccountingFrozenReferenceExporter)));
 }

 sealed class Writer:IFrozenReferenceWriter
 {
  public List<(IIntegrationEvent Fact,string Key,long Version)> Facts{get;}=[];
  public Task WriteAsync(IIntegrationEvent fact,string stableSourceKey,long sourceVersion,CancellationToken cancellationToken){cancellationToken.ThrowIfCancellationRequested();Facts.Add((fact,stableSourceKey,sourceVersion));return Task.CompletedTask;}
 }
 sealed class Execution:IProjectionExecutionContext {public ProjectionExecutionScope? Current{get;set;}}
 sealed class Db(DbContextOptions<Db> options):DbContext(options){protected override void OnModelCreating(ModelBuilder model)=>model.AddItemAccountingSetupEntities();}
 sealed class Store(Db db):IModuleStore<FinanceItemAccountingModule>
 {
  public List<Type> Queried{get;}=[];
  public IQueryable<T> Query<T>()where T:class
  {
   if(typeof(T)!=typeof(PostingGroup) && typeof(T)!=typeof(PostingProfile) && typeof(T)!=typeof(AccountingAssignment) && typeof(T)!=typeof(AdjustmentPostingPolicy))throw new InvalidOperationException("Export read a foreign projection or cache.");
   Queried.Add(typeof(T));return db.Set<T>();
  }
  public void Add<T>(T row)where T:class=>throw new InvalidOperationException("Export mutated source.");public void Remove<T>(T row)where T:class=>throw new InvalidOperationException("Export mutated source.");public Task SaveChangesAsync(CancellationToken ct=default)=>throw new InvalidOperationException("Export saved source.");
  public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default)=>throw new InvalidOperationException("Export published outgoing event.");public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)=>throw new InvalidOperationException("Export opened source write transaction.");
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Guid Tenant{get;}=Guid.NewGuid();public Guid Company{get;}=Guid.NewGuid();public DateTimeOffset Stamp{get;}=new(2026,6,1,12,30,0,TimeSpan.Zero);public Execution Execution{get;}=new();public Db Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public ItemAccountingFrozenReferenceExporter Exporter{get;private set;}=null!;public FrozenExportRequest Request{get;private set;}=null!;SqliteConnection connection=null!;
  public T Row<T>(Guid company)where T:SetupEntity,new()=>new(){Id=Guid.NewGuid(),TenantId=Tenant,CompanyId=company,Version=7,CreatedAt=Stamp,ModifiedAt=Stamp,IsActive=true};
  public static async Task<Fixture> Create(){var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<Db>().UseSqlite(f.connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);f.Request=new(Guid.NewGuid(),Guid.NewGuid(),f.Tenant,"Finance.ItemAccounting",Guid.NewGuid(),1);f.Execution.Current=new("Finance.ItemAccounting",f.Tenant,Guid.Empty,f.Request.GenerationId,ProjectionExecutionKind.FrozenExport,f.Request.OperationId,1,AllCompanies:true);f.Exporter=new(f.Store,f.Execution);return f;}
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
