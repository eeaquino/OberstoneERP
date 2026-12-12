using System.Data;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests.LeaseGuardVerification;

/// <summary>Actual ROOT context/operation + SQLite tests of finite lease/scheduling primitives only. TEST-OWNED plan metadata is NOT a real owner/source proof.</summary>
public sealed class ProjectionRebuildLeaseGuardTests
{
 [Fact]
 public void CapabilityHasNoPublicConstructionMutationOrJsonCreation()
 {
  Assert.Empty(typeof(ProjectionRebuildWorkerLease).GetConstructors());
  Assert.All(typeof(ProjectionRebuildWorkerLease).GetProperties(),p=>Assert.Null(p.SetMethod));
  Assert.Throws<NotSupportedException>(()=>JsonSerializer.Deserialize<ProjectionRebuildWorkerLease>("{}"));
  Assert.All(new[]{"OperationId","ProtocolVersion","TenantId","OldGeneration","NewGeneration","ParticipantsJson","ParticipantManifestDigest","SourceManifestDigest","ConsumerManifestDigest","PlanDigest"},name=>
   Assert.False(typeof(ProjectionRebuildBridgeState).GetProperty(name)!.SetMethod!.IsPublic));
 }
 [Fact]
 public async Task ExactLiveClaimMintsDurablePlanAndWritesOnlyCallerAuthorizedSchedulingEffect()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();
  Assert.Equal(f.Operation.Id,lease.OperationId);Assert.Equal(f.Operation.TenantId,lease.TenantId);Assert.Equal(f.Operation.Generation,lease.NewGeneration);
  Assert.Equal(f.Worker,lease.LeaseOwner);Assert.Equal(1,lease.ClaimNumber);Assert.Equal(f.Plan.PlanDigest,lease.PlanDigest);
  await f.Effect(lease);await using var db=f.Db();var actual=await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleAsync();
  Assert.Equal(1,actual.Version);Assert.Equal(f.Operation.LeaseUntilUtcTicks,actual.LeaseUntilUtcTicks);Assert.Equal(1,actual.ClaimNumber);
  Assert.Equal(1,await f.Cursor());var state=await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleAsync();
  Assert.Equal(2,state.ProtocolVersion);Assert.Null(state.FrozenH0);Assert.Null(state.PreparedHead);Assert.Null(state.FinalHead);Assert.False(state.Published);
  Assert.Null(state.InitialDrainDigest);Assert.Null(state.FinalVerificationDigest);Assert.Equal(ProjectionRebuildBridgePhase.Enrolled,state.Phase);
 }
 [Fact]
 public async Task ActualRootSerializableTransactionIsMandatoryAndNoEffectsEscape()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();await using var db=f.Db();
  await Code("RebuildWorkerLeaseTransactionRequired",()=>new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease));
  await Code("RebuildWorkerLeaseTransactionRequired",()=>MintActualAsync(db,f.Operation.Id,f.Worker,1));
  await using var notRoot=new DbContext(new DbContextOptionsBuilder().UseSqlite(f.ConnectionString).Options);
  await using(var tx=await notRoot.Database.BeginTransactionAsync(IsolationLevel.Serializable))await Code("RebuildWorkerLeaseActualRootContextRequired",()=>new ProjectionRebuildWorkerLeaseGuard().AssertAsync(notRoot,lease));
  Assert.Equal(0,await f.Cursor());
 }
 [Fact]
 public async Task ExpiredLeaseDeniesMintAndEveryEffectEvenWithCurrentClaimAndGateIdentity()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();await using(var db=f.Db())await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtcTicks,DateTime.UtcNow.Ticks-1));
  await Code("RebuildWorkerLeaseExpired",()=>f.Effect(lease));await Code("RebuildWorkerLeaseExpired",()=>f.Mint());Assert.Equal(0,await f.Cursor());
 }
 [Fact]
 public async Task RecoveryClaimTwoMintsOnlyNewWorkerAndOldClaimCannotWrite()
 {
  await using var f=await Fixture.Create();var old=await f.Mint();var nextWorker=Guid.NewGuid();
  await using(var db=f.Db())await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseOwner,(Guid?)nextWorker).SetProperty(x=>x.ClaimNumber,2L).SetProperty(x=>x.Version,x=>x.Version+1));
  await Code("RebuildWorkerLeaseStaleClaim",()=>f.Effect(old));await Code("RebuildWorkerLeaseStaleClaim",()=>f.Mint());Assert.Equal(0,await f.Cursor());
  var next=await f.Mint(nextWorker,2);Assert.Equal(old.PlanDigest,next.PlanDigest);Assert.Equal(old.NewGeneration,next.NewGeneration);await f.Effect(next);Assert.Equal(1,await f.Cursor());
 }
 [Fact]
 public async Task HeartbeatExtensionSameClaimPreservesCapabilityAndGuardDoesNotRenewIt()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();var renewed=DateTime.UtcNow.AddMinutes(10).Ticks;
  await using(var db=f.Db())await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtcTicks,renewed));
  await f.Effect(lease);await using var check=f.Db();Assert.Equal(renewed,(await check.Set<ProjectionRebuildOperation>().AsNoTracking().SingleAsync()).LeaseUntilUtcTicks);
 }
 [Fact]
 public async Task TenantGenerationOrPlanRebindingDeniesOldCapabilityBeforeEffects()
 {
  foreach(var kind in new[]{"Tenant","Generation","Plan"})
  {
   await using var f=await Fixture.Create();var lease=await f.Mint();await using(var db=f.Db())
   {
    if(kind=="Tenant")await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.TenantId,Guid.NewGuid()));
    else if(kind=="Generation")await db.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Generation,Guid.NewGuid()));
    else await db.Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.PlanDigest,RebuildProofs.Digest([42])));
   }
   await Code(kind=="Plan"?"RebuildWorkerLeasePlanMismatch":"RebuildWorkerLeaseBindingMismatch",()=>f.Effect(lease));Assert.Equal(0,await f.Cursor());
  }
 }
 [Fact]
 public async Task MintFailsClosedOnMissingOperationMissingPlanAndInvalidPlanManifest()
 {
  await using(var f=await Fixture.Create())
  {
   await using var db=f.Db();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
   await Code("RebuildWorkerLeaseOperationMissing",()=>MintActualAsync(db,Guid.NewGuid(),f.Worker,1));
  }
  foreach(var kind in new[]{"Missing","Corrupt","Protocol"})
  {
   await using var f=await Fixture.Create();await using(var db=f.Db())
   {
    if(kind=="Missing"){await db.Set<ProjectionRebuildBridgeOwnerWork>().ExecuteDeleteAsync();await db.Set<ProjectionRebuildBridgeState>().ExecuteDeleteAsync();}
    else if(kind=="Corrupt")await db.Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ParticipantsJson,"[]"));
    else await db.Set<ProjectionRebuildBridgeState>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ProtocolVersion,3));
   }
   await Code(kind=="Missing"?"RebuildWorkerLeasePlanMissing":"RebuildWorkerLeasePlanInvalid",()=>f.Mint());
  }
 }
 [Fact]
 public async Task TrackedCounterfeitLeaseFieldsNeverOverrideFreshDurableClaim()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();await using var db=f.Db();var tracked=await db.Set<ProjectionRebuildOperation>().SingleAsync();
  await using(var takeover=f.Db())await takeover.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ClaimNumber,2L).SetProperty(x=>x.LeaseOwner,(Guid?)Guid.NewGuid()));
  tracked.ClaimNumber=1;tracked.LeaseOwner=f.Worker;tracked.LeaseUntilUtcTicks=DateTime.UtcNow.AddYears(1).Ticks;
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
  await Code("RebuildWorkerLeaseStaleClaim",()=>new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease));Assert.Equal(0,await f.Cursor());
 }
 [Fact]
 public async Task GuardLockBlocksTakeoverUntilCommitThenOldCapabilityFails()
 {
  await using var f=await Fixture.Create();var lease=await f.Mint();var nextWorker=Guid.NewGuid();await using var oldDb=f.Db();
  await using(var held=await oldDb.Database.BeginTransactionAsync(IsolationLevel.Serializable))
  {
   await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(oldDb,lease);
   // A real independently connected ROOT context tries to take over while the first transaction owns the row lock.
   var denied=await Task.Run(async()=>
   {
    await using var next=f.Db();try{await next.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseOwner,(Guid?)nextWorker).SetProperty(x=>x.ClaimNumber,2L));return false;}
    catch(SqliteException e) when(e.SqliteErrorCode is 5 or 6){return true;}
   });
   Assert.True(denied);await oldDb.Set<ProjectionRebuildBridgeOwnerWork>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.SchedulingCursor,1L));await held.CommitAsync();
  }
  await using(var next=f.Db())Assert.Equal(1,await next.Set<ProjectionRebuildOperation>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseOwner,(Guid?)nextWorker).SetProperty(x=>x.ClaimNumber,2L)));
  await Code("RebuildWorkerLeaseStaleClaim",()=>f.Effect(lease));Assert.Equal(1,await f.Cursor());
 }
 [Fact]
 public async Task BridgeAndOwnerWorkUseOptimisticVersionCasWithoutClaimingProof()
 {
  await using var f=await Fixture.Create();await using var a=f.Db();await using var b=f.Db();var aa=await a.Set<ProjectionRebuildBridgeState>().SingleAsync();var bb=await b.Set<ProjectionRebuildBridgeState>().SingleAsync();
  aa.Phase=ProjectionRebuildBridgePhase.Preflight;aa.Version++;await a.SaveChangesAsync();bb.Phase=ProjectionRebuildBridgePhase.Completed;bb.Version++;
  await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>b.SaveChangesAsync());
  await using var c=f.Db();await using var d=f.Db();var cc=await c.Set<ProjectionRebuildBridgeOwnerWork>().SingleAsync();var dd=await d.Set<ProjectionRebuildBridgeOwnerWork>().SingleAsync();
  cc.SchedulingCursor=7;cc.Version++;await c.SaveChangesAsync();dd.SchedulingCursor=99;dd.Version++;await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>d.SaveChangesAsync());
  await using var check=f.Db();var actual=await check.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleAsync();Assert.Equal(ProjectionRebuildBridgePhase.Preflight,actual.Phase);Assert.Null(actual.FinalVerificationDigest);Assert.False(actual.Published);
 }
 [Fact]
 public async Task EnrollmentRejectsIncompleteDuplicateWrongSourceOnlyPlansAndUnknownHeadsRemainNull()
 {
  await using var f=await Fixture.Create();var participants=Fixture.Participants();
  foreach(var bad in new[]{participants.Take(11).ToArray(),participants.Append(participants[0]).ToArray(),participants.Select(x=>x.Owner=="Finance.Common"?x with{SourceOnly=false,ProjectionHandlerCount=1}:x).ToArray()})
   Assert.Throws<InvalidOperationException>(()=>ProjectionRebuildBridgeState.Enroll(f.Operation,ProjectionGenerations.Legacy,bad,Fixture.Digest,Fixture.Digest,Fixture.Digest));
  await using var db=f.Db();var metadata=db.Model.FindEntityType(typeof(ProjectionRebuildBridgeState))!;Assert.Equal(new[]{"OperationId"},metadata.FindPrimaryKey()!.Properties.Select(x=>x.Name));Assert.True(metadata.FindProperty("Version")!.IsConcurrencyToken);
  Assert.Equal(new[]{"OperationId","Owner"},db.Model.FindEntityType(typeof(ProjectionRebuildBridgeOwnerWork))!.FindPrimaryKey()!.Properties.Select(x=>x.Name));
 }
 // Invoke the ACTUAL frozen ROOT assembly's internal mint, never a capability constructor or test clone.
 // Preserve synchronous reflection and asynchronous actual guard failures for exact assertions.
 private static async Task<ProjectionRebuildWorkerLease> MintActualAsync(DbContext db,Guid operation,Guid owner,long claim)
 {
  var method=typeof(ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync",BindingFlags.Instance|BindingFlags.NonPublic,null,
   [typeof(DbContext),typeof(Guid),typeof(Guid),typeof(long),typeof(CancellationToken)],null)
   ??throw new InvalidOperationException("ActualRootInternalLeaseMintMissing");
  try{return await (Task<ProjectionRebuildWorkerLease>)method.Invoke(new ProjectionRebuildWorkerLeaseGuard(),[db,operation,owner,claim,CancellationToken.None])!;}
  catch(TargetInvocationException error) when(error.InnerException is not null)
  {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();throw;}
 }
 private static async Task Code(string expected,Func<Task> action){var error=await Assert.ThrowsAsync<InvalidOperationException>(action);Assert.Equal(expected,error.Message);}
 private sealed class ActualRootTestContext(DbContextOptions<OberstoneDbContext> options):OberstoneDbContext(options)
 {protected override void OnModelCreating(ModelBuilder model){base.OnModelCreating(model);model.AddProjectionRebuildBridgeEntities();}}
 private sealed class Fixture: IAsyncDisposable
 {
  public static readonly string Digest=RebuildProofs.Digest([]);
  private readonly SqliteConnection anchor;
  public string ConnectionString{get;}
  public Guid Worker{get;}=Guid.NewGuid();
  public ProjectionRebuildOperation Operation{get;}
  public ProjectionRebuildBridgeState Plan{get;}
  private Fixture(SqliteConnection connection,string connectionString)
  {
   anchor=connection;ConnectionString=connectionString;
   Operation=new(){Id=Guid.NewGuid(),TenantId=Guid.NewGuid(),Generation=Guid.NewGuid(),Mode=RebuildMode.TenantGlobalCatalog,State="Running",LeaseOwner=Worker,ClaimNumber=1,LeaseUntilUtcTicks=DateTime.UtcNow.AddMinutes(5).Ticks};
   Plan=ProjectionRebuildBridgeState.Enroll(Operation,ProjectionGenerations.Legacy,Participants(),Digest,Digest,Digest);
  }
  public static ProjectionParticipant[] Participants()=>SetupComposition.Owners.Select(owner=>new ProjectionParticipant(owner,Digest,owner=="Finance.Common"?0:1,owner=="Finance.Common")).ToArray();
  public ActualRootTestContext Db()=>new(new DbContextOptionsBuilder<OberstoneDbContext>().UseSqlite(ConnectionString).Options);
  public static async Task<Fixture> Create()
  {
   var cs=new SqliteConnectionStringBuilder{DataSource="lease-"+Guid.NewGuid().ToString("N"),Mode=SqliteOpenMode.Memory,Cache=SqliteCacheMode.Shared,DefaultTimeout=1}.ToString();
   var connection=new SqliteConnection(cs);await connection.OpenAsync();var fixture=new Fixture(connection,cs);
   await using var db=fixture.Db();await db.Database.EnsureCreatedAsync();db.Add(fixture.Operation);db.Add(fixture.Plan);
   db.Add(new ProjectionRebuildBridgeOwnerWork{OperationId=fixture.Operation.Id,Owner="Finance.ItemAccounting",ParticipantManifestDigest=fixture.Plan.ParticipantManifestDigest,SourceManifestDigest=Digest,ConsumerManifestDigest=Digest});await db.SaveChangesAsync();return fixture;
  }
  public async Task<ProjectionRebuildWorkerLease> Mint(Guid? owner=null,long claim=1)
  {await using var db=Db();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);var lease=await MintActualAsync(db,Operation.Id,owner??Worker,claim);await tx.CommitAsync();return lease;}
  public async Task Effect(ProjectionRebuildWorkerLease lease)
  {await using var db=Db();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease);await db.Set<ProjectionRebuildBridgeOwnerWork>().ExecuteUpdateAsync(s=>s.SetProperty(x=>x.SchedulingCursor,x=>x.SchedulingCursor+1));await tx.CommitAsync();}
  public async Task<long> Cursor(){await using var db=Db();return await db.Set<ProjectionRebuildBridgeOwnerWork>().AsNoTracking().Select(x=>x.SchedulingCursor).SingleAsync();}
  public async ValueTask DisposeAsync()=>await anchor.DisposeAsync();
 }
}
