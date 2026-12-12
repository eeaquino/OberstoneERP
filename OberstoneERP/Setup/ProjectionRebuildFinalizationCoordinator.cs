using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public interface IProjectionRebuildSourceOnlyFinalEvidenceReader
{
 Task<SourceOnlyPublicationEvidence> ReadAsync(OberstoneDbContext db,IServiceProvider sameScopedServices,ProjectionRebuildWorkerLease lease,long fixedFinalHead,CancellationToken ct=default);
}
public interface IProjectionRebuildFinalizer
{
 Task<ProjectionRebuildFinalBarrierEvidence> VerifyAndSealFinalBarrierAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default);
 Task ReleaseAllAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default);
 Task<ProjectionRebuildAbortEvidence> AbortBeforePublicationAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default);
}
public sealed record ProjectionRebuildOwnerFinalEvidence(string Owner,Guid GateToken,Guid DatasetId,string SourceManifestDigest,string ConsumerManifestDigest,long AppliedThrough,long RowCount,string CanonicalDigest,string ProgressDigest);
public sealed class ProjectionRebuildFinalBarrierEvidence
{
 internal ProjectionRebuildFinalBarrierEvidence(){}
 public Guid OperationId{get;internal set;} public Guid TenantId{get;internal set;} public Guid NewGeneration{get;internal set;}
 public string PlanDigest{get;internal set;}="";public string ParticipantManifestDigest{get;internal set;}="";
 public long FinalHead{get;internal set;} public long CreationClaim{get;internal set;}
 public string InitialDrainDigest{get;internal set;}="";public string FinalDrainDigest{get;internal set;}="";
 public string GatesJson{get;internal set;}="[]";public string OwnersJson{get;internal set;}="[]";public string SourceOnlyFinalDigest{get;internal set;}="";
 public string ProofDigest{get;internal set;}="";
}
public sealed class ProjectionRebuildAbortEvidence
{
 internal ProjectionRebuildAbortEvidence(){}
 public Guid OperationId{get;internal set;} public Guid TenantId{get;internal set;} public Guid OldGeneration{get;internal set;} public Guid NewGeneration{get;internal set;}
 public long CreationClaim{get;internal set;} public string PlanDigest{get;internal set;}="";public string ParticipantManifestDigest{get;internal set;}="";
 public string GatesJson{get;internal set;}="[]";public string PurityPolicyDigest{get;internal set;}="";public string ProofDigest{get;internal set;}="";
}
public static class ProjectionRebuildFinalizationModel
{
 public static ModelBuilder AddProjectionRebuildFinalizationEntities(this ModelBuilder model)
 {
  model.Entity<ProjectionRebuildFinalBarrierEvidence>(b=>{b.ToTable("__Setup_ProjectionRebuildFinalBarrier");b.HasKey(x=>x.OperationId);b.Property(x=>x.OperationId).ValueGeneratedNever();b.Property(x=>x.GatesJson).HasMaxLength(32768);b.Property(x=>x.OwnersJson).HasMaxLength(65536);foreach(var name in new[]{"PlanDigest","ParticipantManifestDigest","InitialDrainDigest","FinalDrainDigest","SourceOnlyFinalDigest","ProofDigest"})b.Property<string>(name).HasMaxLength(64).IsRequired();});
  model.Entity<ProjectionRebuildAbortEvidence>(b=>{b.ToTable("__Setup_ProjectionRebuildAbortEvidence");b.HasKey(x=>x.OperationId);b.Property(x=>x.OperationId).ValueGeneratedNever();b.Property(x=>x.GatesJson).HasMaxLength(32768);foreach(var name in new[]{"PlanDigest","ParticipantManifestDigest","PurityPolicyDigest","ProofDigest"})b.Property<string>(name).HasMaxLength(64).IsRequired();});return model;
 }
}

/// <summary>ROOT-only finalization: scheduling counters never substitute for independent final evidence. No original event log, SDK offsets, master/history, business or outbox writes.</summary>
public sealed class ProjectionRebuildFinalizationCoordinator(IServiceScopeFactory scopes):IProjectionRebuildFinalizer
{
 public static (string Source,string Consumer) CaptureManifestDigests(IServiceProvider services)
 {
  var participants=ProjectionFenceDrainCoordinator.RequiredParticipants(services).OrderBy(x=>x.Owner,StringComparer.Ordinal).ToArray();
  var source=services.GetServices<IFrozenReferenceExporter>().Concat(services.GetServices<IFrozenDerivedReferenceExporter>()).SelectMany(x=>x.ContractTypes.Select(t=>new{Owner=x.Owner,Type=t})).Distinct().OrderBy(x=>x.Owner,StringComparer.Ordinal).ThenBy(x=>x.Type.FullName,StringComparer.Ordinal);
  return (Digest(source.Select(x=>new{x.Owner,ContractName=x.Type.FullName,AssemblyName=x.Type.Assembly.GetName().Name}).ToArray()),Digest(participants.Where(x=>!x.SourceOnly).Select(x=>new{x.Owner,x.ManifestHash}).ToArray()));
 }
 public async Task<ProjectionRebuildFinalBarrierEvidence> VerifyAndSealFinalBarrierAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default)
 {
  await using var scope=scopes.CreateAsyncScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<OberstoneDbContext>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(await Terminal(db,lease,"Succeeded",ct)){var receipt=await db.Set<ProjectionRebuildFinalBarrierEvidence>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);await tx.CommitAsync(ct);return receipt;}
  var frame=await Frame.Create(db,sp,lease,ct);var observed=await VerifyCurrent(frame,ct);var saved=await Seal(frame,observed,ct);
  await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return saved;
 }
 public async Task ReleaseAllAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default)
 {
  await using var scope=scopes.CreateAsyncScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<OberstoneDbContext>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(await Terminal(db,lease,"Succeeded",ct)){await tx.CommitAsync(ct);return;}
  var frame=await Frame.Create(db,sp,lease,ct);var stored=await db.Set<ProjectionRebuildFinalBarrierEvidence>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==lease.OperationId,ct)??throw Denied("RebuildFinalBarrierMissing");Validate(stored,frame);
  // Repeat ALL independent actual/expected/progress and source policy checks under the retained locks.
  var observed=await VerifyCurrent(frame,ct);Match(stored,observed);await ApplyCoverage(frame,observed,ct);
  await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);ClearGates(frame);Complete(frame,"Succeeded",ProjectionRebuildBridgePhase.Completed,"FinalBarrierReleased");
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 }
 public async Task<ProjectionRebuildAbortEvidence> AbortBeforePublicationAsync(ProjectionRebuildWorkerLease lease,CancellationToken ct=default)
 {
  await using var scope=scopes.CreateAsyncScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<OberstoneDbContext>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(await Terminal(db,lease,"Cancelled",ct)){var receipt=await db.Set<ProjectionRebuildAbortEvidence>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);await tx.CommitAsync(ct);return receipt;}
  var frame=await Frame.Create(db,sp,lease,ct);if(frame.Epoch?.Published==true || frame.Bridge.Published || frame.PointerGeneration!=frame.Bridge.OldGeneration)throw Denied("RebuildAbortPublishedOrPointerChanged");
  var fenced=frame.Gates.Count(x=>x.Fenced);if(fenced!=0 && fenced!=12)throw Denied("RebuildAbortPartialFence");
  var purity=await Purity(frame,ct);var evidence=new ProjectionRebuildAbortEvidence{OperationId=lease.OperationId,TenantId=lease.TenantId,OldGeneration=frame.Bridge.OldGeneration,NewGeneration=lease.NewGeneration,CreationClaim=lease.ClaimNumber,PlanDigest=lease.PlanDigest,ParticipantManifestDigest=frame.Bridge.ParticipantManifestDigest,GatesJson=Gates(frame),PurityPolicyDigest=purity};evidence.ProofDigest=AbortDigest(evidence);
  if(await db.Set<ProjectionRebuildAbortEvidence>().AnyAsync(x=>x.OperationId==lease.OperationId,ct))throw Denied("RebuildAbortEvidenceConflict");
  db.Add(evidence);await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);ClearGates(frame);Complete(frame,"Cancelled",ProjectionRebuildBridgePhase.Cancelled,"OldContextResumed");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return evidence;
 }
 private sealed record Observed(long Head,string Initial,string Final,string Gates,string Owners,string Source);
 private static async Task<Observed> VerifyCurrent(Frame f,CancellationToken ct)
 {
  if(f.Epoch is null || !f.Epoch.Published || !f.Bridge.Published || f.PointerGeneration!=f.Lease.NewGeneration || f.Gates.Count!=12 || f.Gates.Any(x=>!x.Fenced || !x.Prepared || x.GateToken==Guid.Empty))throw Denied("RebuildFinalPublishedAllGatesRequired");
  var runtime=f.Services.GetRequiredService<ProjectionEpochRuntime>();if(!ReferenceEquals(runtime.Context,f.Db))throw Denied("RebuildFinalSameContextRequired");
  return await runtime.WithWorkerLeaseAsync(f.Lease,async()=>
  {
  var initial=await ProjectionFenceDrainCoordinator.ReadInitialEvidenceAsync(f.Db,f.Services,f.Lease.OperationId,f.Lease.ClaimNumber,ct);
  var final=await ProjectionFenceDrainCoordinator.ReadFinalEvidenceAsync(f.Db,f.Services,f.Lease.OperationId,f.Lease.ClaimNumber,ct);
  if(final.LogHead<initial.LogHead || f.Bridge.FinalHead is long pinned && pinned!=final.LogHead || f.Bridge.PreparedHead is long cut && cut>final.LogHead || final.LogHead<f.Operation.CutoverHead)throw Denied("RebuildFinalFixedHeadMismatch");
  var dataset=f.Services.GetRequiredService<ProjectionDatasetCoordinator>();var builders=f.Services.GetServices<IOwnerExpectedProjectionBuilder>().ToArray();var readers=f.Services.GetServices<IOwnerActualProjectionReader>().ToArray();
  var owners=new List<ProjectionRebuildOwnerFinalEvidence>();
  foreach(var participant in f.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   var gate=f.Gates.Single(x=>x.Owner==participant.Owner);using var execution=await runtime.EnterPostPublicationVerificationAsync(f.Lease.OperationId,participant.Owner,f.Lease.ClaimNumber,gate.GateToken,ct);
   var source=await dataset.SelectedDatasetAsync(f.Lease.OperationId,participant.Owner,f.Lease.TenantId,f.Lease.NewGeneration,f.Lease.ClaimNumber,ct);
   var selectedSeal=await f.Db.Set<ProjectionDatasetSeal>().AsNoTracking().SingleAsync(x=>x.Id==source.Binding.DatasetId,ct);
   if(selectedSeal.InitialDatasetId==Guid.Empty || selectedSeal.FinalDrainBindingDigest!=final.BindingDigest)throw Denied("RebuildFinalDatasetStageMismatch");
   if(source.Binding.Head!=final.LogHead || source.Binding.ConsumerManifestDigest!=participant.ManifestHash)throw Denied("RebuildFinalDatasetHeadMismatch");
   var expected=await builders.Single(x=>x.Owner==participant.Owner).BuildAsync(source,ct);var actual=await readers.Single(x=>x.Owner==participant.Owner).ReadAsync(source.Binding,ct);var progress=await dataset.ReadAsync(source.Binding,ct);
   if(expected.Binding!=source.Binding || actual.Binding!=source.Binding || progress.Binding!=source.Binding || expected.RowCount<0 || expected.RowCount!=actual.RowCount || expected.Digest!=actual.Digest || !RebuildProofs.IsDigest(actual.Digest) || progress.AppliedThrough!=final.LogHead || !RebuildProofs.IsDigest(progress.ProofDigest))throw Denied("RebuildFinalIndependentEvidenceMismatch");
   owners.Add(new(participant.Owner,gate.GateToken,source.Binding.DatasetId,source.Binding.SourceManifestDigest,source.Binding.ConsumerManifestDigest,progress.AppliedThrough,actual.RowCount,actual.Digest,progress.ProofDigest));
  }
  if(owners.Count!=11)throw Denied("RebuildFinalElevenConsumersRequired");
  var sourceReader=f.Services.GetRequiredService<IProjectionRebuildSourceOnlyFinalEvidenceReader>();var policy=await sourceReader.ReadAsync(f.Db,f.Services,f.Lease,final.LogHead,ct);
  var persisted=await f.Db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().SingleAsync(x=>x.OperationId==f.Lease.OperationId && x.Owner=="Finance.Common" && x.Phase==SourceOnlyPublicationPhase.Final,ct);
  var sourceGate=f.Gates.Single(x=>x.Owner=="Finance.Common");
  if(policy.ProofDigest!=persisted.ProofDigest || !RebuildProofs.IsDigest(policy.ProofDigest) || policy.OperationId!=f.Lease.OperationId || policy.TenantId!=f.Lease.TenantId || policy.NewGeneration!=f.Lease.NewGeneration || policy.Phase!=SourceOnlyPublicationPhase.Final || policy.Owner!="Finance.Common" || policy.GateToken!=sourceGate.GateToken || policy.SourceManifestDigest!=f.Participants.Single(x=>x.SourceOnly).ManifestHash || policy.RequiredHead!=final.LogHead || policy.CoveredThrough!=final.LogHead || policy.PhaseDrainProofDigest!=final.BindingDigest || policy.InitialDrainProofDigest!=initial.BindingDigest || policy.CreationClaim>f.Lease.ClaimNumber || policy.ExpectedProjectionRows!=0 || policy.ActualProjectionRows!=0 || policy.EmptyProjectionPolicyDigest!=sourceGate.PreparedDigest)throw Denied("RebuildFinalSourcePolicyMismatch");
  return new Observed(final.LogHead,initial.BindingDigest,final.BindingDigest,Gates(f),JsonSerializer.Serialize(owners),policy.ProofDigest);
  },ct);
 }
 private static async Task<ProjectionRebuildFinalBarrierEvidence> Seal(Frame f,Observed observed,CancellationToken ct)
 {
  var stored=await f.Db.Set<ProjectionRebuildFinalBarrierEvidence>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==f.Lease.OperationId,ct);
  if(stored is not null){Validate(stored,f);Match(stored,observed);await ApplyCoverage(f,observed,ct);return stored;}
  var row=new ProjectionRebuildFinalBarrierEvidence{OperationId=f.Lease.OperationId,TenantId=f.Lease.TenantId,NewGeneration=f.Lease.NewGeneration,PlanDigest=f.Lease.PlanDigest,ParticipantManifestDigest=f.Bridge.ParticipantManifestDigest,FinalHead=observed.Head,CreationClaim=f.Lease.ClaimNumber,InitialDrainDigest=observed.Initial,FinalDrainDigest=observed.Final,GatesJson=observed.Gates,OwnersJson=observed.Owners,SourceOnlyFinalDigest=observed.Source};row.ProofDigest=BarrierDigest(row);f.Db.Add(row);await ApplyCoverage(f,observed,ct);f.Bridge.FinalVerificationDigest=row.ProofDigest;f.Bridge.Phase=ProjectionRebuildBridgePhase.Release;f.Bridge.Version++;return row;
 }
 private static async Task ApplyCoverage(Frame f,Observed observed,CancellationToken ct)
 {
  var owners=JsonSerializer.Deserialize<ProjectionRebuildOwnerFinalEvidence[]>(observed.Owners)!;
   var work=await f.Db.Set<ProjectionRebuildBridgeOwnerWork>().Where(x=>x.OperationId==f.Lease.OperationId).ToArrayAsync(ct);
   if(work.Length!=12 || !work.Select(x=>x.Owner).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(f.Participants.Select(x=>x.Owner).OrderBy(x=>x,StringComparer.Ordinal)))throw Denied("RebuildFinalOwnerWorkIncomplete");
   foreach(var row in work)
   {
    var participant=f.Participants.Single(x=>x.Owner==row.Owner);
    if(row.SourceOnly!=participant.SourceOnly || row.ParticipantManifestDigest!=participant.ManifestHash || row.SourceManifestDigest!=f.Bridge.SourceManifestDigest || row.ConsumerManifestDigest!=(participant.SourceOnly?"":participant.ManifestHash))throw Denied("RebuildFinalOwnerWorkBindingChanged");
    row.Prepared=true;row.FinalVerified=true;row.RequiredHead=observed.Head;row.Phase=ProjectionRebuildBridgePhase.FinalVerify;
    if(row.SourceOnly)row.ReferencedProofDigest=observed.Source;
    else{var owner=owners.Single(x=>x.Owner==row.Owner);row.DatasetId=owner.DatasetId;row.SchedulingCursor=owner.AppliedThrough;row.ReferencedProofDigest=owner.CanonicalDigest;}
    row.Version++;
   }
  foreach(var gate in f.Gates){gate.DrainedThrough=observed.Head;gate.PreparedThrough=gate.Owner=="Finance.Common"?observed.Head:owners.Single(x=>x.Owner==gate.Owner).AppliedThrough;if(gate.Owner!="Finance.Common")gate.PreparedDigest=owners.Single(x=>x.Owner==gate.Owner).CanonicalDigest;gate.Version++;}
  f.Bridge.FinalHead=observed.Head;f.Bridge.FinalDrainDigest=observed.Final;f.Operation.FinalHead=observed.Head;
 }
 private static void Match(ProjectionRebuildFinalBarrierEvidence b,Observed x)
 {if(b.FinalHead!=x.Head || b.InitialDrainDigest!=x.Initial || b.FinalDrainDigest!=x.Final || b.GatesJson!=x.Gates || b.OwnersJson!=x.Owners || b.SourceOnlyFinalDigest!=x.Source)throw Denied("RebuildFinalBarrierCurrentEvidenceChanged");}
 private static void Validate(ProjectionRebuildFinalBarrierEvidence b,Frame f)
 {if(b.OperationId!=f.Lease.OperationId || b.TenantId!=f.Lease.TenantId || b.NewGeneration!=f.Lease.NewGeneration || b.PlanDigest!=f.Lease.PlanDigest || b.ParticipantManifestDigest!=f.Bridge.ParticipantManifestDigest || b.CreationClaim<1 || b.CreationClaim>f.Lease.ClaimNumber || b.ProofDigest!=BarrierDigest(b) || f.Bridge.FinalVerificationDigest!=b.ProofDigest || f.Bridge.FinalHead!=b.FinalHead || f.Operation.FinalHead!=b.FinalHead)throw Denied("RebuildFinalBarrierInvalid");}
 private static string Gates(Frame f)=>JsonSerializer.Serialize(f.Gates.OrderBy(x=>x.Owner,StringComparer.Ordinal).Select(x=>new{x.Owner,x.GateToken}));
 private static void ClearGates(Frame f)
 {foreach(var gate in f.Gates){gate.Fenced=false;gate.OperationId=Guid.Empty;gate.StandbyGeneration=Guid.Empty;gate.GateToken=Guid.Empty;gate.Prepared=false;gate.PreparedThrough=-1;gate.DrainedThrough=-1;gate.PreparedDigest="";gate.Version++;}}
 private static void Complete(Frame f,string state,ProjectionRebuildBridgePhase phase,string action)
 {
  if(f.TenantGate.ActiveOperationId!=f.Lease.OperationId)throw Denied("RebuildFinalTenantMutexChanged");
  f.TenantGate.ActiveOperationId=null;f.TenantGate.Version++;f.Bridge.Phase=phase;f.Bridge.Version++;f.Operation.State=state;f.Operation.Stage=RebuildStage.Release;f.Operation.SafeErrorCode=null;f.Operation.LeaseOwner=null;f.Operation.LeaseUntilUtcTicks=0;f.Operation.Version++;f.Operation.UpdatedUtcTicks=DateTime.UtcNow.Ticks;
  f.Db.Add(new ProjectionRebuildAudit{Id=Guid.CreateVersion7(),OperationId=f.Operation.Id,OperationVersion=f.Operation.Version,RecordedUtcTicks=DateTime.UtcNow.Ticks,Action=action,Stage=f.Operation.Stage.ToString(),SafeCode="",TraceId="",IdempotencyKeyDigest=""});
 }
 private static async Task<string> Purity(Frame f,CancellationToken ct)
 {
  var progress=await f.Db.Set<ProjectionReplayProgress>().AsNoTracking().Where(x=>x.OperationId==f.Lease.OperationId).Take(10001).ToArrayAsync(ct);if(progress.Length>10000)throw Denied("RebuildAbortProgressBoundExceeded");
  foreach(var row in progress)
  {
   var p=f.Participants.SingleOrDefault(x=>x.Owner==row.Owner);if(p is null || p.SourceOnly || row.TenantId!=f.Lease.TenantId || row.GenerationId!=f.Lease.NewGeneration || row.HandlerManifestDigest!=p.ManifestHash || row.GreatestClaim<1 || row.GreatestClaim>f.Lease.ClaimNumber || !Enum.IsDefined(row.Phase) || !RebuildProofs.IsDigest(row.ProofDigest) || row.Cursor<row.StartAfter || row.Cursor>row.DatasetHead)throw Denied("RebuildAbortUntrustedShadowProgress");
  }
  var exports=await f.Db.Set<FrozenExportState>().AsNoTracking().Where(x=>x.OperationId==f.Lease.OperationId).Take(25).ToArrayAsync(ct);if(exports.Length>24)throw Denied("RebuildAbortExportBoundExceeded");
  var frozen=f.Services.GetRequiredService<FrozenExportCoordinator>();foreach(var export in exports){if(export.TenantId!=f.Lease.TenantId || export.GenerationId!=f.Lease.NewGeneration || !f.Participants.Any(x=>x.Owner==export.Owner) || !Enum.IsDefined(export.Kind) || !export.Sealed || export.ClaimNumber<1 || export.ClaimNumber>f.Lease.ClaimNumber)throw Denied("RebuildAbortUntrustedReadonlyExport");await frozen.ReadChunkAsync(export.Id,export.TenantId,export.Owner,export.ChunkCount,ct);}
  if(await f.Db.Set<ProjectionGenerationReceipt>().AsNoTracking().AnyAsync(x=>x.GenerationId==f.Lease.NewGeneration && x.TenantId!=f.Lease.TenantId,ct))throw Denied("RebuildAbortForeignGenerationReceipt");
  // This authenticates ROOT's closed pure replay/readonly-source pipeline policy, NOT a historical full-master snapshot or protection against external manual SQL.
  return Digest(new{Policy="ROOT-V2-StandbyProjectionOnly-FixedNewGeneration-ReadonlyFrozenExport-NoSdkOffsetWrites-v1",f.Bridge.ParticipantManifestDigest,f.Bridge.SourceManifestDigest,f.Bridge.ConsumerManifestDigest,Progress=progress.OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Owner,x.GenerationId,x.HandlerManifestDigest,x.ProofDigest}),Exports=exports.OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Owner,x.Kind,x.BindingDigest})});
 }
 private sealed record Frame(OberstoneDbContext Db,IServiceProvider Services,ProjectionRebuildWorkerLease Lease,ProjectionRebuildOperation Operation,ProjectionRebuildBridgeState Bridge,ProjectionEpochOperation? Epoch,Guid PointerGeneration,ProjectionRebuildTenantGate TenantGate,ProjectionParticipant[] Participants,List<ProjectionModuleEpoch> Gates)
 {
  public static async Task<Frame> Create(OberstoneDbContext db,IServiceProvider sp,ProjectionRebuildWorkerLease lease,CancellationToken ct)
  {
   await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);
   var bridge=await db.Set<ProjectionRebuildBridgeState>().SingleAsync(x=>x.OperationId==lease.OperationId,ct);var op=await db.Set<ProjectionRebuildOperation>().SingleAsync(x=>x.Id==lease.OperationId,ct);
   var participants=ProjectionFenceDrainCoordinator.RequiredParticipants(sp).OrderBy(x=>x.Owner,StringComparer.Ordinal).ToArray();if(participants.Length!=12 || !JsonSerializer.Deserialize<ProjectionParticipant[]>(bridge.ParticipantsJson)!.OrderBy(x=>x.Owner,StringComparer.Ordinal).SequenceEqual(participants))throw Denied("RebuildFinalParticipantManifestChanged");
   var digests=CaptureManifestDigests(sp);if(bridge.SourceManifestDigest!=digests.Source || bridge.ConsumerManifestDigest!=digests.Consumer)throw Denied("RebuildFinalSourceOrConsumerManifestChanged");
   if(ProjectionRebuildPlanCompiler.Compile(sp).Digest!=lease.PlanDigest || bridge.PlanDigest!=lease.PlanDigest)throw Denied("RebuildFinalDependencyPlanChanged");
   if(sp.GetServices<ProjectionHandlerRegistration>().Distinct().Count(x=>x.Role==RebuildHandlerRole.Projection && SetupComposition.Owners.Contains(x.Owner))!=62)throw Denied("RebuildFinalClosedProjectionRolesChanged");
   var epoch=await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==lease.OperationId,ct);if(epoch is not null && (epoch.TenantId!=lease.TenantId || epoch.NewGeneration!=lease.NewGeneration || epoch.OldGeneration!=bridge.OldGeneration || !JsonSerializer.Deserialize<ProjectionParticipant[]>(epoch.ParticipantsJson)!.OrderBy(x=>x.Owner,StringComparer.Ordinal).SequenceEqual(participants)))throw Denied("RebuildFinalEpochBindingMismatch");
   var pointer=db.Set<RootTenantProjectionVisibility>().Where(x=>x.TenantId==lease.TenantId);await pointer.ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Version,x=>x.Version),ct);var generation=await pointer.AsNoTracking().Select(x=>(Guid?)x.GenerationId).SingleOrDefaultAsync(ct)??ProjectionGenerations.Legacy;
   var mutexQuery=db.Set<ProjectionRebuildTenantGate>().Where(x=>x.TenantId==lease.TenantId);await mutexQuery.ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Version,x=>x.Version),ct);var mutex=await mutexQuery.SingleAsync(ct);if(mutex.ActiveOperationId!=lease.OperationId)throw Denied("RebuildFinalTenantMutexChanged");
   var gates=new List<ProjectionModuleEpoch>();foreach(var p in participants)
   {
    var query=db.Set<ProjectionModuleEpoch>().Where(x=>x.TenantId==lease.TenantId && x.Owner==p.Owner);await query.ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Version,x=>x.Version),ct);var gate=await query.SingleOrDefaultAsync(ct);
    if(gate is null){if(epoch is not null || bridge.Phase!=ProjectionRebuildBridgePhase.Enrolled)throw Denied("RebuildFinalGateMissing");continue;}
    if(gate.OperationId==Guid.Empty && epoch is null && bridge.Phase==ProjectionRebuildBridgePhase.Enrolled && !gate.Fenced && !gate.Prepared && gate.GateToken==Guid.Empty)continue;
    if(gate.OperationId!=lease.OperationId || gate.StandbyGeneration!=lease.NewGeneration || gate.GreatestClaim!=lease.ClaimNumber || gate.Fenced!=(gate.GateToken!=Guid.Empty))throw Denied("RebuildFinalGateClaimMismatch");gates.Add(gate);
   }
   return new(db,sp,lease,op,bridge,epoch,generation,mutex,participants,gates);
  }
 }
 private static async Task<bool> Terminal(OberstoneDbContext db,ProjectionRebuildWorkerLease lease,string state,CancellationToken ct)
 {
  var op=await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==lease.OperationId,ct);if(op?.State!=state)return false;
  var bridge=await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);if(op.TenantId!=lease.TenantId || op.Generation!=lease.NewGeneration || bridge.PlanDigest!=lease.PlanDigest || bridge.Phase!=(state=="Succeeded"?ProjectionRebuildBridgePhase.Completed:ProjectionRebuildBridgePhase.Cancelled))throw Denied("RebuildFinalTerminalBindingMismatch");
  if(state=="Succeeded"){var row=await db.Set<ProjectionRebuildFinalBarrierEvidence>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);if(row.ProofDigest!=BarrierDigest(row) || row.ProofDigest!=bridge.FinalVerificationDigest || row.PlanDigest!=lease.PlanDigest || row.TenantId!=lease.TenantId || row.NewGeneration!=lease.NewGeneration)throw Denied("RebuildFinalTerminalProofInvalid");}
  else{var row=await db.Set<ProjectionRebuildAbortEvidence>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);if(row.ProofDigest!=AbortDigest(row) || row.PlanDigest!=lease.PlanDigest || row.TenantId!=lease.TenantId || row.NewGeneration!=lease.NewGeneration)throw Denied("RebuildAbortTerminalProofInvalid");}
  return true;
 }
 private static string BarrierDigest(ProjectionRebuildFinalBarrierEvidence x)=>Digest(new{x.OperationId,x.TenantId,x.NewGeneration,x.PlanDigest,x.ParticipantManifestDigest,x.FinalHead,x.CreationClaim,x.InitialDrainDigest,x.FinalDrainDigest,x.GatesJson,x.OwnersJson,x.SourceOnlyFinalDigest});
 private static string AbortDigest(ProjectionRebuildAbortEvidence x)=>Digest(new{x.OperationId,x.TenantId,x.OldGeneration,x.NewGeneration,x.CreationClaim,x.PlanDigest,x.ParticipantManifestDigest,x.GatesJson,x.PurityPolicyDigest});
 private static string Digest<T>(T x)=>RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(x));
 private static InvalidOperationException Denied(string code)=>new(code);
}
