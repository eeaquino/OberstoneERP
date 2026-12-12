using System.Data;
using System.Reflection;
using Anoi.ModuleMessenger.DependencyInjection;
using Anoi.ModuleMessenger.EntityFrameworkCore.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.FinalizationVerification;

/// <summary>Actual ROOT/12 real exporters/62 real roles and SQLite. Genuine abort positives; finalization negatives ONLY until updated guarded/proof reader ABI binaries are available.</summary>
public sealed class ProjectionRebuildFinalizationTests
{
 [Fact] public async Task AllTwelveGenuineHeldGatesAbortAtomicallyWithOldPointerAndUntouchedLogOutbox()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();var before=await f.Infrastructure();var proof=await f.Coordinator.AbortBeforePublicationAsync(lease);Assert.Equal(f.Id,proof.OperationId);Assert.Equal(ProjectionGenerations.Legacy,proof.OldGeneration);Assert.Equal(f.Generation,proof.NewGeneration);Assert.True(RebuildProofs.IsDigest(proof.PurityPolicyDigest));
  await using var scope=f.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<TestDb>();var operation=await db.Set<ProjectionRebuildOperation>().SingleAsync();Assert.Equal("Cancelled",operation.State);Assert.Null(operation.LeaseOwner);Assert.Null((await db.Set<ProjectionRebuildTenantGate>().SingleAsync()).ActiveOperationId);Assert.Equal(12,await db.Set<ProjectionModuleEpoch>().CountAsync());Assert.All(await db.Set<ProjectionModuleEpoch>().ToArrayAsync(),g=>{Assert.False(g.Fenced);Assert.Equal(Guid.Empty,g.OperationId);});Assert.Equal(ProjectionGenerations.Legacy,(await db.Set<RootTenantProjectionVisibility>().SingleAsync()).GenerationId);Assert.False((await db.Set<ProjectionEpochOperation>().SingleAsync()).Published);Assert.Equal(before,await f.Infrastructure());Assert.Equal(1,await db.Set<ProjectionRebuildAudit>().CountAsync());Assert.Empty(await db.Set<ProjectionRebuildFinalBarrierEvidence>().ToArrayAsync());
  var repeated=await f.Coordinator.AbortBeforePublicationAsync(lease);Assert.Equal(proof.ProofDigest,repeated.ProofDigest);Assert.Equal(1,await db.Set<ProjectionRebuildAudit>().CountAsync());
 }
 [Fact] public async Task BeforeBeginZeroFenceAbortDoesNotCreateOrClearUnownedGates()
 {await using var f=await Fixture.Create(false);var lease=await f.Mint();await f.Coordinator.AbortBeforePublicationAsync(lease);await using var s=f.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<TestDb>();Assert.Empty(await db.Set<ProjectionModuleEpoch>().ToArrayAsync());Assert.Empty(await db.Set<ProjectionEpochOperation>().ToArrayAsync());Assert.Equal("Cancelled",(await db.Set<ProjectionRebuildOperation>().SingleAsync()).State);}
 [Fact] public async Task StaleOrExpiredCapabilityMakesZeroAbortEffects()
 {
  foreach(var expired in new[]{false,true}){await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope()){var db=s.ServiceProvider.GetRequiredService<TestDb>();if(expired)await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(x=>x.SetProperty(p=>p.LeaseUntilUtcTicks,DateTime.UtcNow.Ticks-1));else await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(x=>x.SetProperty(p=>p.ClaimNumber,2L));}await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));await f.Held();}
 }
 [Fact] public async Task TwelfthGateClaimMismatchKeepsEveryGateMutexStatusAndProofUnchanged()
 {await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope())await s.ServiceProvider.GetRequiredService<TestDb>().Set<ProjectionModuleEpoch>().Where(x=>x.Owner=="Purchasing.Common").ExecuteUpdateAsync(x=>x.SetProperty(g=>g.GreatestClaim,2L));await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));await f.Held();}
 [Fact] public async Task PostPublicationOrChangedOldPointerCannotAbort()
 {
  foreach(var published in new[]{true,false}){await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope()){var db=s.ServiceProvider.GetRequiredService<TestDb>();if(published)await db.Set<ProjectionEpochOperation>().ExecuteUpdateAsync(x=>x.SetProperty(e=>e.Published,true));else await db.Set<RootTenantProjectionVisibility>().ExecuteUpdateAsync(x=>x.SetProperty(e=>e.GenerationId,Guid.NewGuid()));}await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));await f.Held();}
 }
 [Fact] public async Task UntrustedOldGenerationReplayProgressDeniesAbortWithoutTouchingOffsets()
 {await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope()){var sp=s.ServiceProvider;var db=sp.GetRequiredService<TestDb>();db.Add(new ProjectionReplayProgress{Id=Guid.NewGuid(),OperationId=f.Id,TenantId=f.Tenant,GenerationId=ProjectionGenerations.Legacy,Owner="Finance.ItemAccounting",HandlerManifestDigest=ProjectionReplayCoordinator.ClosedConsumerManifestDigest(sp,"Finance.ItemAccounting"),GreatestClaim=1,ProofDigest=Fixture.Digest,DatasetDigest=Fixture.Digest});await db.SaveChangesAsync();}await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));await f.Held();}
 [Fact] public async Task ChangedClosedSourceManifestCannotResumeOldContext()
 {await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope())await s.ServiceProvider.GetRequiredService<TestDb>().Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(x=>x.SetProperty(p=>p.SourceManifestDigest,Fixture.Digest));await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));await f.Held();}
 [Fact] public async Task LegacyFakePreparedMetadataIsNotFinalBarrierOrPositiveVerification()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();await using(var s=f.Services.CreateAsyncScope()){var db=s.ServiceProvider.GetRequiredService<TestDb>();await db.Set<ProjectionModuleEpoch>().ExecuteUpdateAsync(x=>x.SetProperty(g=>g.Prepared,true).SetProperty(g=>g.PreparedThrough,999L).SetProperty(g=>g.DrainedThrough,999L).SetProperty(g=>g.PreparedDigest,Fixture.Digest));}
  await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.VerifyAndSealFinalBarrierAsync(lease));var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.ReleaseAllAsync(lease));Assert.Equal("RebuildFinalBarrierMissing",error.Message);await f.Held();
 }
 [Fact] public async Task TerminalReceiptCorruptionIsRejectedOnReadonlyRetry()
 {await using var f=await Fixture.Create();var lease=await f.Mint();await f.Coordinator.AbortBeforePublicationAsync(lease);await using(var s=f.Services.CreateAsyncScope())await s.ServiceProvider.GetRequiredService<TestDb>().Set<ProjectionRebuildAbortEvidence>().ExecuteUpdateAsync(x=>x.SetProperty(p=>p.ProofDigest,Fixture.Digest));await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Coordinator.AbortBeforePublicationAsync(lease));}
 public sealed class TestDb(DbContextOptions<OberstoneDbContext> options):OberstoneDbContext(options)
 {protected override void OnModelCreating(ModelBuilder b){base.OnModelCreating(b);b.AddProjectionRebuildFinalizationEntities();}}
 private sealed class Fixture(SqliteConnection anchor,ServiceProvider services):IAsyncDisposable
 {
  public static string Digest=>RebuildProofs.Digest([]);public ServiceProvider Services{get;}=services;public Guid Id{get;}=Guid.NewGuid();public Guid Tenant{get;}=Guid.NewGuid();public Guid Generation{get;}=Guid.NewGuid();public Guid Worker{get;}=Guid.NewGuid();
  public ProjectionRebuildFinalizationCoordinator Coordinator=>new(Services.GetRequiredService<IServiceScopeFactory>());
  public static async Task<Fixture> Create(bool fence=true)
  {
   var anchor=new SqliteConnection($"Data Source=finalization-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False;Default Timeout=1");await anchor.OpenAsync();var services=new ServiceCollection().AddLogging();services.AddScoped<TestDb>(_=>new(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(anchor.ConnectionString).Options));services.AddScoped<OberstoneDbContext>(s=>s.GetRequiredService<TestDb>());services.AddSingleton<IHttpContextAccessor,HttpContextAccessor>();services.AddScoped(typeof(IModuleStore<>),typeof(ModuleStore<>));SetupComposition.AddSetupModules(services);services.AddReliableErpMessaging(c=>c.UseEntityFrameworkCore<TestDb>());Ef10MessagingStorageRegistration.AddEf10MessagingStorage<TestDb>(services);services.AddProjectionEpochInfrastructure();var provider=services.BuildServiceProvider(new ServiceProviderOptions{ValidateScopes=true});var f=new Fixture(anchor,provider);
   await using var scope=provider.CreateAsyncScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<TestDb>();await db.Database.EnsureCreatedAsync();var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();var participants=ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray();Assert.Equal(12,participants.Length);Assert.Equal(62,sp.GetServices<ProjectionHandlerRegistration>().Distinct().Count(x=>x.Role==RebuildHandlerRole.Projection));
   if(fence){await runtime.BeginAsync(f.Id,f.Tenant,f.Generation,participants);foreach(var p in participants){await runtime.PrepareStandbyAsync(f.Id,p.Owner,1);await runtime.FenceAsync(f.Id,p.Owner,1);}}
   var operation=new ProjectionRebuildOperation{Id=f.Id,TenantId=f.Tenant,Generation=f.Generation,Mode=RebuildMode.TenantGlobalCatalog,State="Running",ClaimNumber=1,LeaseOwner=f.Worker,LeaseUntilUtcTicks=DateTime.UtcNow.AddMinutes(5).Ticks};var digests=ProjectionRebuildFinalizationCoordinator.CaptureManifestDigests(sp);var bridge=ProjectionRebuildBridgeState.Enroll(operation,ProjectionGenerations.Legacy,participants,digests.Source,digests.Consumer,ProjectionRebuildPlanCompiler.Compile(sp).Digest);if(fence)bridge.Phase=ProjectionRebuildBridgePhase.FenceDrain;db.AddRange(operation,bridge,new ProjectionRebuildTenantGate{TenantId=f.Tenant,ActiveOperationId=f.Id},new ConsumerOffset{ConsumerName="existing-original-live-consumer",LastProcessedSequenceNumber=73,UpdatedAt=DateTimeOffset.Parse("2025-06-07T08:09:10Z")});await db.SaveChangesAsync();return f;
  }
  public async Task<ProjectionRebuildWorkerLease> Mint()
  {await using var scope=Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<TestDb>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);var method=typeof(ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync",BindingFlags.Instance|BindingFlags.NonPublic)!;var lease=await (Task<ProjectionRebuildWorkerLease>)method.Invoke(new ProjectionRebuildWorkerLeaseGuard(),[db,Id,Worker,1L,CancellationToken.None])!;await tx.CommitAsync();return lease;}
  public async Task Held(){await using var s=Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<TestDb>();Assert.Equal("Running",(await db.Set<ProjectionRebuildOperation>().SingleAsync()).State);Assert.Equal(Id,(await db.Set<ProjectionRebuildTenantGate>().SingleAsync()).ActiveOperationId);Assert.Equal(12,await db.Set<ProjectionModuleEpoch>().CountAsync(x=>x.Fenced && x.OperationId==Id));Assert.Empty(await db.Set<ProjectionRebuildFinalBarrierEvidence>().ToArrayAsync());Assert.Empty(await db.Set<ProjectionRebuildAbortEvidence>().ToArrayAsync());Assert.Empty(await db.Set<ProjectionRebuildAudit>().ToArrayAsync());}
  public async Task<string> Infrastructure(){await using var s=Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<TestDb>();var offsets=await db.Set<ConsumerOffset>().AsNoTracking().OrderBy(x=>x.ConsumerName).Select(x=>new{x.ConsumerName,x.LastProcessedSequenceNumber,x.UpdatedAt}).ToArrayAsync();return $"{await db.Set<EventLog>().CountAsync()}:{await db.Set<OutboxMessage>().CountAsync()}:{await db.Set<ProjectionGenerationReceipt>().CountAsync()}:{System.Text.Json.JsonSerializer.Serialize(offsets)}";}
  public async ValueTask DisposeAsync(){await Services.DisposeAsync();await anchor.DisposeAsync();}
 }
}
