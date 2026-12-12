using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed record ProjectionRebuildBridgeStepResult(string State,ProjectionRebuildBridgePhase Phase,string? SafeCode,bool Published);
public interface IProjectionRebuildBridge
{
 Task<ProjectionRebuildBridgeStepResult> TakeBoundedStepAsync(Guid operationId,Guid workerId,long currentClaim,CancellationToken ct=default);
}

/// <summary>Actual ROOT protocol scheduling. Each effect helper authenticates its own transaction; checkpoint rows never substitute for seals, progress or independent canonical proofs.</summary>
public sealed class ProjectionRebuildBridgeCoordinator(IServiceScopeFactory scopes):IProjectionRebuildBridge
{
 public async Task<ProjectionRebuildBridgeStepResult> TakeBoundedStepAsync(Guid operationId,Guid workerId,long currentClaim,CancellationToken ct=default)
 {
  var lease=await EnrollAndMint(operationId,workerId,currentClaim,ct);
  var s=await Snapshot(lease,ct);
  // Adoption is admission metadata, not the bounded action: executor claims advance every step.
  await AdoptClaims(lease,s,ct);
  s=await Snapshot(lease,ct);
  if(s.Epoch?.Published==true && !s.Bridge.Published){await Checkpoint(lease,(db,b,o)=>{b.Published=true;b.Phase=ProjectionRebuildBridgePhase.FinalDrain;},ct);return new("Running",ProjectionRebuildBridgePhase.FinalDrain,null,true);}
  if(s.Operation.CancellationRequested && !s.Bridge.Published)
  {await new ProjectionRebuildFinalizationCoordinator(scopes).AbortBeforePublicationAsync(lease,ct);return new("Cancelled",ProjectionRebuildBridgePhase.Cancelled,null,false);}
  if(s.Operation.CancellationRequested && s.Bridge.Published && !s.Bridge.AbortRequested)await Checkpoint(lease,(db,b,o)=>b.AbortRequested=true,ct);
  switch(s.Bridge.Phase)
  {
   case ProjectionRebuildBridgePhase.Enrolled:
    await InScope(async(sp,db)=>
    {
     await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();
     await runtime.WithWorkerLeaseAsync(lease,async()=>{await runtime.BeginAsync(lease.OperationId,lease.TenantId,lease.NewGeneration,ProjectionFenceDrainCoordinator.RequiredParticipants(sp),ct);foreach(var p in ProjectionFenceDrainCoordinator.RequiredParticipants(sp))await runtime.PrepareStandbyAsync(lease.OperationId,p.Owner,lease.ClaimNumber,ct);},ct);await tx.CommitAsync(ct);
    });await Move(lease,ProjectionRebuildBridgePhase.FenceDrain,ct);return new("Running",ProjectionRebuildBridgePhase.FenceDrain,null,false);
   case ProjectionRebuildBridgePhase.FenceDrain:
    var initial=await new ProjectionFenceDrainCoordinator(scopes).FenceAllAndDrainAsync(lease.OperationId,lease.ClaimNumber,ct,lease);
    if(initial.State!=ProjectionFenceDrainState.Drained || initial.Evidence is null)return new("WaitingOutbox",s.Bridge.Phase,initial.SafeReason??"WaitingOutbox",false);
    await Checkpoint(lease,(db,b,o)=>{if(b.FrozenH0 is long h && h!=initial.Evidence.LogHead)throw Denied("RebuildBridgeInitialHeadChanged");b.FrozenH0=initial.Evidence.LogHead;b.InitialDrainDigest=initial.Evidence.BindingDigest;b.Phase=ProjectionRebuildBridgePhase.AuthoritativeFreeze;},ct);return new("Running",ProjectionRebuildBridgePhase.AuthoritativeFreeze,null,false);
   case ProjectionRebuildBridgePhase.AuthoritativeFreeze:
    if(await FreezeOne(lease,s,s.Plan.Authoritative.Select(x=>x.Owner).ToArray(),ProjectionImportKind.AuthoritativeFrozen,ct))return Running(s);
    await Move(lease,ProjectionRebuildBridgePhase.InitialReplay,ct);return new("Running",ProjectionRebuildBridgePhase.InitialReplay,null,false);
   case ProjectionRebuildBridgePhase.InitialReplay:
    if(await ReplayLogOne(lease,s,s.Bridge.FrozenH0??throw Denied("RebuildBridgeInitialHeadMissing"),0,false,ct))return Running(s);
    await Move(lease,ProjectionRebuildBridgePhase.AuthoritativeImport,ct);return new("Running",ProjectionRebuildBridgePhase.AuthoritativeImport,null,false);
   case ProjectionRebuildBridgePhase.AuthoritativeImport:
    if(await ImportOne(lease,s,s.Plan.Authoritative.Select(x=>x.Owner).ToArray(),ProjectionImportKind.AuthoritativeFrozen,ct))return Running(s);
    await Move(lease,ProjectionRebuildBridgePhase.DerivedCatalogs,ct);return new("Running",ProjectionRebuildBridgePhase.DerivedCatalogs,null,false);
   case ProjectionRebuildBridgePhase.DerivedCatalogs:
   case ProjectionRebuildBridgePhase.DerivedAccountingEngineering:
    var wave=s.Bridge.Phase==ProjectionRebuildBridgePhase.DerivedCatalogs?0:1;var producers=s.Plan.DerivedWaves[wave].ToArray();
    if(await FreezeOne(lease,s,producers,ProjectionImportKind.DerivedReconciliation,ct) || await ImportOne(lease,s,producers,ProjectionImportKind.DerivedReconciliation,ct))return Running(s);
    var next=wave==0?ProjectionRebuildBridgePhase.DerivedAccountingEngineering:ProjectionRebuildBridgePhase.PrepareCanonical;await Move(lease,next,ct);return new("Running",next,null,false);
   case ProjectionRebuildBridgePhase.PrepareCanonical:
    if(await PrepareOne(lease,s,ct))return Running(s);await Move(lease,ProjectionRebuildBridgePhase.Publish,ct);return new("Running",ProjectionRebuildBridgePhase.Publish,null,false);
   case ProjectionRebuildBridgePhase.Publish:
    await InScope(async(sp,db)=>{var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();await runtime.WithWorkerLeaseAsync(lease,async()=>{var head=s.Bridge.PreparedHead??throw Denied("RebuildBridgeCutoverHeadMissing");if(await db.Set<ProjectionRebuildOperation>().AsNoTracking().AnyAsync(x=>x.Id==lease.OperationId && x.CancellationRequested,ct))throw Denied("RebuildBridgeCancellationBeforePublication");foreach(var p in s.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal)){var gate=await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x=>x.TenantId==lease.TenantId && x.Owner==p.Owner,ct);using var execution=await runtime.EnterDerivedExportAsync(lease.OperationId,p.Owner,lease.ClaimNumber,ct);var proof=await sp.GetServices<IProjectionGenerationVerifier>().Single(x=>x.Owner==p.Owner).VerifyAsync(lease.TenantId,lease.NewGeneration,ct);if(proof.AppliedThrough!=head || proof.Digest!=gate.PreparedDigest || gate.PreparedThrough!=head)throw Denied("RebuildBridgeCutoverCurrentEvidenceChanged");}await ProjectionSourceOnlyPublicationCoordinator.ReadAuthenticatedEvidenceAsync(db,sp,lease.OperationId,lease.ClaimNumber,SourceOnlyPublicationPhase.Prepared,head,ct);await runtime.PublishTenantEpochAsync(lease.OperationId,head,ct);},ct);});
    await Checkpoint(lease,(db,b,o)=>{b.Published=true;b.Phase=ProjectionRebuildBridgePhase.FinalDrain;},ct);return new("Running",ProjectionRebuildBridgePhase.FinalDrain,null,true);
   case ProjectionRebuildBridgePhase.FinalDrain:
    var final=await new ProjectionFenceDrainCoordinator(scopes).CaptureFinalHeadAsync(lease.OperationId,lease.ClaimNumber,ct,lease);
    if(final.State!=ProjectionFenceDrainState.Drained || final.Evidence is null)return new("WaitingOutbox",s.Bridge.Phase,final.SafeReason??"WaitingOutbox",true);
    await Checkpoint(lease,(db,b,o)=>{if(b.FinalHead is long h && h!=final.Evidence.LogHead)throw Denied("RebuildBridgeFinalHeadChanged");b.FinalHead=final.Evidence.LogHead;b.FinalDrainDigest=final.Evidence.BindingDigest;b.Phase=ProjectionRebuildBridgePhase.FinalCatchUp;},ct);return new("Running",ProjectionRebuildBridgePhase.FinalCatchUp,null,true);
   case ProjectionRebuildBridgePhase.FinalCatchUp:
    if(await FinalCatchUpOne(lease,s,ct))return Running(s);await Move(lease,ProjectionRebuildBridgePhase.FinalVerify,ct);return new("Running",ProjectionRebuildBridgePhase.FinalVerify,null,true);
   case ProjectionRebuildBridgePhase.FinalVerify:
    await new ProjectionRebuildFinalizationCoordinator(scopes).VerifyAndSealFinalBarrierAsync(lease,ct);return new("Running",ProjectionRebuildBridgePhase.Release,null,true);
   case ProjectionRebuildBridgePhase.Release:
    await new ProjectionRebuildFinalizationCoordinator(scopes).ReleaseAllAsync(lease,ct);return new("Succeeded",ProjectionRebuildBridgePhase.Completed,null,true);
   default:throw Denied("RebuildBridgePhaseNotSupported");
  }
 }
 private sealed record State(ProjectionRebuildOperation Operation,ProjectionRebuildBridgeState Bridge,ProjectionEpochOperation? Epoch,ProjectionRebuildExecutionPlan Plan,ProjectionParticipant[] Participants,ProjectionRebuildBridgeOwnerWork[] Work,FrozenExportState[] Exports,ProjectionReplayProgress[] Progress,ProjectionModuleEpoch[] Gates,ProjectionDatasetSeal[] Datasets,SourceOnlyPublicationEvidence[] SourcePolicies);
 private async Task<ProjectionRebuildWorkerLease> EnrollAndMint(Guid id,Guid worker,long claim,CancellationToken ct)
 {
  if(id==Guid.Empty || worker==Guid.Empty || claim<1)throw Denied("RebuildBridgeWorkerIdentityInvalid");
  await using var scope=scopes.CreateAsyncScope();var sp=scope.ServiceProvider;var plan=Preflight(sp);var db=sp.GetRequiredService<OberstoneDbContext>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var op=await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)??throw Denied("RebuildBridgeOperationMissing");
  if(await db.Set<ProjectionRebuildOperation>().Where(x=>x.Id==id && x.Version==op.Version && x.LeaseOwner==worker && x.ClaimNumber==claim && x.LeaseUntilUtcTicks>DateTime.UtcNow.Ticks && x.State=="Running").ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtcTicks,x=>x.LeaseUntilUtcTicks),ct)!=1)throw Denied("RebuildBridgeWorkerLeaseInvalid");
  if(!await db.Set<ProjectionRebuildTenantGate>().AnyAsync(x=>x.TenantId==op.TenantId && x.ActiveOperationId==id,ct))throw Denied("RebuildBridgeTenantMutexMissing");
  var bridge=await db.Set<ProjectionRebuildBridgeState>().SingleOrDefaultAsync(x=>x.OperationId==id,ct);
  if(bridge is null)
  {
   var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();var old=await runtime.CurrentGenerationAsync(op.TenantId,ct);var participants=ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray();var digests=ProjectionRebuildFinalizationCoordinator.CaptureManifestDigests(sp);
   bridge=ProjectionRebuildBridgeState.Enroll(op,old,participants,digests.Source,digests.Consumer,plan.Digest);db.Add(bridge);
   foreach(var p in participants)db.Add(new ProjectionRebuildBridgeOwnerWork{OperationId=id,Owner=p.Owner,SourceOnly=p.SourceOnly,ParticipantManifestDigest=p.ManifestHash,SourceManifestDigest=digests.Source,ConsumerManifestDigest=p.SourceOnly?"":p.ManifestHash,AuthoritativeExportId=ExportId(id,p.Owner,ProjectionImportKind.AuthoritativeFrozen,plan.Digest),DerivedExportId=plan.Derived.Any(x=>x.Owner==p.Owner)?ExportId(id,p.Owner,ProjectionImportKind.DerivedReconciliation,plan.Digest):null});
   await db.SaveChangesAsync(ct);
  }
  if(bridge.PlanDigest!=plan.Digest)throw Denied("RebuildBridgeDependencyPlanChanged");var lease=await new ProjectionRebuildWorkerLeaseGuard().MintAsync(db,id,worker,claim,ct);await tx.CommitAsync(ct);return lease;
 }
 private static ProjectionRebuildExecutionPlan Preflight(IServiceProvider sp)
 {
  var plan=ProjectionRebuildPlanCompiler.Compile(sp);if(plan.DerivedWaves.Count!=2)throw Denied("RebuildBridgeDependencyWaveProtocolUnsupported");
  _=sp.GetRequiredService<ProjectionReplayCoordinator>();_=sp.GetRequiredService<ProjectionDatasetCoordinator>();_=sp.GetRequiredService<FrozenExportCoordinator>();_=sp.GetRequiredService<IProjectionRebuildLeaseGuard>();_=sp.GetRequiredService<IFrozenProjectionFactReader>();_=sp.GetRequiredService<IProjectionProgressEvidenceReader>();_=sp.GetRequiredService<IProjectionRebuildFinalizer>();_=sp.GetRequiredService<IProjectionRebuildSourceOnlyFinalEvidenceReader>();_=sp.GetRequiredService<ProjectionSourceOnlyPublicationCoordinator>();_=sp.GetRequiredService<ProjectionFenceDrainCoordinator>();
  var expected=SetupComposition.Owners.Where(x=>x!="Finance.Common").OrderBy(x=>x,StringComparer.Ordinal);if(!sp.GetServices<IProjectionGenerationVerifier>().Select(x=>x.Owner).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(expected))throw Denied("RebuildBridgeVerifierCompositionIncomplete");return plan;
 }
 private async Task<State> Snapshot(ProjectionRebuildWorkerLease lease,CancellationToken ct)
 {
  await using var scope=scopes.CreateAsyncScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<OberstoneDbContext>();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);var plan=Preflight(sp);if(plan.Digest!=lease.PlanDigest)throw Denied("RebuildBridgeDependencyPlanChanged");
  var op=await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleAsync(x=>x.Id==lease.OperationId,ct);var bridge=await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleAsync(x=>x.OperationId==lease.OperationId,ct);var epoch=await db.Set<ProjectionEpochOperation>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==lease.OperationId,ct);
  var work=await db.Set<ProjectionRebuildBridgeOwnerWork>().AsNoTracking().Where(x=>x.OperationId==lease.OperationId).OrderBy(x=>x.Owner).ToArrayAsync(ct);if(work.Length!=12)throw Denied("RebuildBridgeOwnerWorkIncomplete");
  var exports=await db.Set<FrozenExportState>().AsNoTracking().Where(x=>x.OperationId==lease.OperationId).ToArrayAsync(ct);var progress=await db.Set<ProjectionReplayProgress>().AsNoTracking().Where(x=>x.OperationId==lease.OperationId).Take(10001).ToArrayAsync(ct);if(progress.Length>10000)throw Denied("RebuildBridgeProgressBoundExceeded");
  var gates=await db.Set<ProjectionModuleEpoch>().AsNoTracking().Where(x=>x.TenantId==lease.TenantId).ToArrayAsync(ct);var datasets=await db.Set<ProjectionDatasetSeal>().AsNoTracking().Where(x=>x.OperationId==lease.OperationId).Take(100).ToArrayAsync(ct);var policies=await db.Set<SourceOnlyPublicationEvidence>().AsNoTracking().Where(x=>x.OperationId==lease.OperationId).ToArrayAsync(ct);await tx.CommitAsync(ct);
  return new(op,bridge,epoch,plan,ProjectionFenceDrainCoordinator.RequiredParticipants(sp).ToArray(),work,exports,progress,gates,datasets,policies);
 }
 private async Task<bool> AdoptClaims(ProjectionRebuildWorkerLease lease,State s,CancellationToken ct)
 {
  if(s.Epoch is null)return false;
  if(s.Gates.Count(x=>x.OperationId==lease.OperationId)!=12)throw Denied("RebuildBridgeAllGateOwnershipRequired");if(s.Gates.Where(x=>x.OperationId==lease.OperationId).All(x=>x.GreatestClaim==lease.ClaimNumber))return false;
  await InScope(async(sp,db)=>{await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();await runtime.WithWorkerLeaseAsync(lease,async()=>{foreach(var p in s.Participants.OrderBy(x=>x.Owner,StringComparer.Ordinal)){var gate=await db.Set<ProjectionModuleEpoch>().AsNoTracking().SingleAsync(x=>x.TenantId==lease.TenantId && x.Owner==p.Owner,ct);if(gate.GreatestClaim>lease.ClaimNumber)throw Denied("RebuildBridgeGateClaimAhead");if(gate.GreatestClaim==lease.ClaimNumber)continue;if(s.Epoch.Published)await runtime.RecoverPublishedClaimAsync(lease.OperationId,p.Owner,gate.GreatestClaim,lease.ClaimNumber,gate.GateToken,ct);else await runtime.PrepareStandbyAsync(lease.OperationId,p.Owner,lease.ClaimNumber,ct);}},ct);await tx.CommitAsync(ct);});return true;
 }
 private async Task<bool> FreezeOne(ProjectionRebuildWorkerLease lease,State s,string[] owners,ProjectionImportKind kind,CancellationToken ct)
 {
  foreach(var owner in owners.OrderBy(x=>x,StringComparer.Ordinal))
  {
   var id=kind==ProjectionImportKind.AuthoritativeFrozen?s.Work.Single(x=>x.Owner==owner).AuthoritativeExportId!.Value:s.Work.Single(x=>x.Owner==owner).DerivedExportId!.Value;
   var saved=s.Exports.SingleOrDefault(x=>x.Id==id);if(saved is not null){if(!saved.Sealed || saved.OperationId!=lease.OperationId || saved.GenerationId!=lease.NewGeneration || saved.Kind!=kind || saved.Owner!=owner)throw Denied("RebuildBridgeExportBindingInvalid");continue;}
   await InScope(async(sp,db)=>{var frozen=sp.GetRequiredService<FrozenExportCoordinator>();var request=new FrozenExportRequest(lease.OperationId,id,lease.TenantId,owner,lease.NewGeneration,lease.ClaimNumber,100);if(kind==ProjectionImportKind.AuthoritativeFrozen)await frozen.GuardedFreezeAsync(request,lease,ct);else await frozen.GuardedFreezeDerivedAsync(request,lease,ct);});return true;
  }return false;
 }
 private async Task<bool> ImportOne(ProjectionRebuildWorkerLease lease,State s,string[] owners,ProjectionImportKind kind,CancellationToken ct)
 {
  foreach(var producer in owners.OrderBy(x=>x,StringComparer.Ordinal))foreach(var consumer in s.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   var export=s.Exports.Single(x=>x.Owner==producer && x.Kind==kind);var plan=(kind==ProjectionImportKind.AuthoritativeFrozen?s.Plan.Authoritative:s.Plan.Derived).Single(x=>x.Owner==producer);
   var relevant=await InScope(sp=>Task.FromResult(sp.GetServices<IOwnerExpectedProjectionBuilder>().Single(x=>x.Owner==consumer.Owner).SourceContracts.Any(x=>x.Publisher==producer && plan.Contracts.Contains(x.ContractName))));if(!relevant)continue;
   var phase=kind==ProjectionImportKind.AuthoritativeFrozen?ProjectionReplayPhase.AuthoritativeFacts:ProjectionReplayPhase.DerivedFacts;var digest=Digest(new{ExportId=export.Id,Digest=export.Digest,BindingDigest=export.BindingDigest,Kind=export.Kind,SourceHead=export.SourceHead,FactCount=export.FactCount});
   if(Done(s,lease,consumer,phase,export.Id,digest,export.FactCount,0))continue;
   await InScope(async(sp,db)=>{await sp.GetRequiredService<ProjectionReplayCoordinator>().DispatchFrozenBatchAsync(new(lease.OperationId,consumer.Owner,lease.TenantId,lease.NewGeneration,lease.ClaimNumber,export.Id,kind,100,lease),ct);});return true;
  }return false;
 }
 private async Task<bool> ReplayLogOne(ProjectionRebuildWorkerLease lease,State s,long head,long start,bool final,CancellationToken ct)
 {
  foreach(var p in s.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   if(Done(s,lease,p,ProjectionReplayPhase.Log,Guid.Empty,Digest(new{DatasetLogHead=head,StartAfter=start}),head,start))continue;
   await InScope(async(sp,db)=>{await sp.GetRequiredService<ProjectionReplayCoordinator>().ReplayLogBatchAsync(new(lease.OperationId,p.Owner,lease.TenantId,lease.NewGeneration,lease.ClaimNumber,head,start,100,lease),ct);});return true;
  }return false;
 }
 private async Task<bool> PrepareOne(ProjectionRebuildWorkerLease lease,State s,CancellationToken ct)
 {
  if(s.Bridge.PreparedHead is null)
  {await InScope(async(sp,db)=>{await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await new ProjectionRebuildWorkerLeaseGuard().AssertAsync(db,lease,ct);var head=await db.Set<Anoi.ModuleMessenger.EntityFrameworkCore.Entities.EventLogPosition>().AsNoTracking().Where(x=>x.Id==1).Select(x=>(long?)x.LastSequenceNumber).SingleOrDefaultAsync(ct)??0;var bridge=await db.Set<ProjectionRebuildBridgeState>().SingleAsync(x=>x.OperationId==lease.OperationId,ct);bridge.PreparedHead=head;bridge.Version++;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);});return true;}
  var head=s.Bridge.PreparedHead.Value;
  foreach(var p in s.Participants.OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   var gate=s.Gates.Single(x=>x.Owner==p.Owner);if(gate.DrainedThrough>=head)continue;await InScope(async(sp,db)=>{await sp.GetRequiredService<FrozenExportCoordinator>().GuardedDrainAsync(lease.OperationId,p.Owner,lease.ClaimNumber,gate.GateToken,lease.TenantId,lease,ct);});return true;
  }
  if(!s.SourcePolicies.Any(x=>x.Phase==SourceOnlyPublicationPhase.Prepared) || !s.Work.Single(x=>x.SourceOnly).Prepared)
  {var finance=s.Work.Single(x=>x.SourceOnly).AuthoritativeExportId!.Value;var proof=await new ProjectionSourceOnlyPublicationCoordinator(scopes).PrepareAsync(lease.OperationId,lease.ClaimNumber,finance,head,ct,lease);await Checkpoint(lease,(db,b,o)=>{var work=db.Set<ProjectionRebuildBridgeOwnerWork>().Single(x=>x.OperationId==lease.OperationId && x.SourceOnly);work.Prepared=true;work.RequiredHead=head;work.Phase=ProjectionRebuildBridgePhase.PrepareCanonical;work.ReferencedProofDigest=proof.ProofDigest;work.Version++;},ct);return true;}
  foreach(var p in s.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   var row=s.Datasets.SingleOrDefault(x=>x.ConsumerOwner==p.Owner && x.InitialDatasetId==Guid.Empty);
   if(row is null)
   {await InScope(async(sp,db)=>{var sources=Sources(sp,lease,s,p.Owner);var dataset=await sp.GetRequiredService<ProjectionDatasetCoordinator>().SealAsync(new(lease.OperationId,lease.TenantId,lease.NewGeneration,p.Owner,lease.ClaimNumber,sources,head,lease),ct);await SaveDatasetWork(lease,p.Owner,dataset.Binding.DatasetId,ct);});return true;}
   if(row.Head!=head)throw Denied("RebuildBridgePreparedDatasetHeadChanged");
   if(!Done(s,lease,p,ProjectionReplayPhase.Log,Guid.Empty,Digest(new{DatasetLogHead=head,StartAfter=row.FrozenHead}),head,row.FrozenHead))
   {await InScope(async(sp,db)=>{await sp.GetRequiredService<ProjectionReplayCoordinator>().ReplayLogBatchAsync(new(lease.OperationId,p.Owner,lease.TenantId,lease.NewGeneration,lease.ClaimNumber,head,row.FrozenHead,100,lease),ct);});return true;}
   var gate=s.Gates.Single(x=>x.Owner==p.Owner);if(gate.Prepared && gate.PreparedThrough==head && s.Work.Single(x=>x.Owner==p.Owner) is var preparedWork && preparedWork.Prepared && preparedWork.RequiredHead==head && preparedWork.ReferencedProofDigest==gate.PreparedDigest)continue;
   await InScope(async(sp,db)=>{var runtime=sp.GetRequiredService<ProjectionEpochRuntime>();await runtime.WithWorkerLeaseAsync(lease,async()=>{ProjectionOwnerVerification proof;using(await runtime.EnterDerivedExportAsync(lease.OperationId,p.Owner,lease.ClaimNumber,ct))proof=await sp.GetServices<IProjectionGenerationVerifier>().Single(x=>x.Owner==p.Owner).VerifyAsync(lease.TenantId,lease.NewGeneration,ct);if(proof.AppliedThrough!=head)throw Denied("RebuildBridgePreparedProgressHeadMismatch");await runtime.MarkPreparedAsync(lease.OperationId,p.Owner,lease.ClaimNumber,gate.GateToken,head,proof.Digest,ct);var work=await db.Set<ProjectionRebuildBridgeOwnerWork>().SingleAsync(x=>x.OperationId==lease.OperationId && x.Owner==p.Owner,ct);work.Prepared=true;work.RequiredHead=head;work.Phase=ProjectionRebuildBridgePhase.PrepareCanonical;work.ReferencedProofDigest=proof.Digest;work.Version++;await db.SaveChangesAsync(ct);},ct);});return true;
  }
  await Checkpoint(lease,(db,b,o)=>o.CutoverHead=head,ct);return false;
 }
 private async Task<bool> FinalCatchUpOne(ProjectionRebuildWorkerLease lease,State s,CancellationToken ct)
 {
  var head=s.Bridge.FinalHead??throw Denied("RebuildBridgeFinalHeadMissing");foreach(var p in s.Participants.Where(x=>!x.SourceOnly).OrderBy(x=>x.Owner,StringComparer.Ordinal))
  {
   var initial=s.Datasets.Single(x=>x.ConsumerOwner==p.Owner && x.InitialDatasetId==Guid.Empty);var final=s.Datasets.SingleOrDefault(x=>x.ConsumerOwner==p.Owner && x.InitialDatasetId==initial.Id);
   if(final is null){await InScope(async(sp,db)=>{var dataset=await sp.GetRequiredService<ProjectionDatasetCoordinator>().SealFinalAsync(new(initial.Id,p.Owner,lease),ct);await SaveDatasetWork(lease,p.Owner,dataset.Binding.DatasetId,ct);});return true;}
   if(final.Head!=head)throw Denied("RebuildBridgeFinalDatasetHeadChanged");
   if(Done(s,lease,p,ProjectionReplayPhase.Log,Guid.Empty,Digest(new{DatasetLogHead=head,StartAfter=final.FrozenHead}),head,final.FrozenHead))continue;
   await InScope(async(sp,db)=>{await sp.GetRequiredService<ProjectionReplayCoordinator>().ReplayFinalLogBatchAsync(new(final.Id,p.Owner,lease,100),ct);});return true;
  }
  if(!s.SourcePolicies.Any(x=>x.Phase==SourceOnlyPublicationPhase.Final)){await new ProjectionSourceOnlyPublicationCoordinator(scopes).VerifyFinalAsync(lease.OperationId,lease.ClaimNumber,s.Work.Single(x=>x.SourceOnly).AuthoritativeExportId!.Value,head,ct,lease);return true;}return false;
 }
 private static IReadOnlyList<ProjectionDatasetSource> Sources(IServiceProvider sp,ProjectionRebuildWorkerLease lease,State s,string owner)
 {
  var registry=sp.GetRequiredService<FrozenContractRegistry>();var builder=sp.GetServices<IOwnerExpectedProjectionBuilder>().Single(x=>x.Owner==owner);var result=new List<ProjectionDatasetSource>();foreach(var source in builder.SourceContracts)
  {
   foreach(var kind in new[]{ProjectionImportKind.AuthoritativeFrozen,ProjectionImportKind.DerivedReconciliation})
   {
    var plans=kind==ProjectionImportKind.AuthoritativeFrozen?s.Plan.Authoritative:s.Plan.Derived;if(!plans.Any(x=>x.Owner==source.Publisher && x.Contracts.Contains(source.ContractName)))continue;
    var export=s.Exports.Single(x=>x.Owner==source.Publisher && x.Kind==kind && x.Sealed);result.Add(new(source.Publisher,registry.Resolve(source.ContractName),source.SourceAlias,export.Id,kind));
   }
  }return result;
 }
 private static bool Done(State s,ProjectionRebuildWorkerLease lease,ProjectionParticipant p,ProjectionReplayPhase phase,Guid export,string digest,long head,long start)
 {
  var row=s.Progress.SingleOrDefault(x=>x.Owner==p.Owner && x.Phase==phase && x.ExportId==export && x.DatasetDigest==digest);if(row is null)return false;
  if(row.GenerationId!=lease.NewGeneration || row.TenantId!=lease.TenantId || row.HandlerManifestDigest!=p.ManifestHash || row.GreatestClaim>lease.ClaimNumber || row.DatasetHead!=head || row.StartAfter!=start || row.Cursor>head || row.Cursor<start || !RebuildProofs.IsDigest(row.ProofDigest))throw Denied("RebuildBridgeReplayProgressBindingInvalid");return row.Cursor==head && row.Scanned==head-start;
 }
 private async Task SaveDatasetWork(ProjectionRebuildWorkerLease lease,string owner,Guid id,CancellationToken ct)=>await Checkpoint(lease,(db,b,o)=>{var row=db.Set<ProjectionRebuildBridgeOwnerWork>().Single(x=>x.OperationId==lease.OperationId && x.Owner==owner);row.DatasetId=id;row.Version++;},ct);
 private async Task Move(ProjectionRebuildWorkerLease lease,ProjectionRebuildBridgePhase phase,CancellationToken ct)=>await Checkpoint(lease,(db,b,o)=>b.Phase=phase,ct);
 private async Task Checkpoint(ProjectionRebuildWorkerLease lease,Action<OberstoneDbContext,ProjectionRebuildBridgeState,ProjectionRebuildOperation> action,CancellationToken ct)
 {
  await InScope(async(sp,db)=>{await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var guard=new ProjectionRebuildWorkerLeaseGuard();await guard.AssertAsync(db,lease,ct);var bridge=await db.Set<ProjectionRebuildBridgeState>().SingleAsync(x=>x.OperationId==lease.OperationId,ct);var op=await db.Set<ProjectionRebuildOperation>().SingleAsync(x=>x.Id==lease.OperationId,ct);action(db,bridge,op);bridge.Version++;op.Version++;op.UpdatedUtcTicks=DateTime.UtcNow.Ticks;await guard.AssertAsync(db,lease,ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);});
 }
 private async Task InScope(Func<IServiceProvider,OberstoneDbContext,Task> action){await using var scope=scopes.CreateAsyncScope();await action(scope.ServiceProvider,scope.ServiceProvider.GetRequiredService<OberstoneDbContext>());}
 private async Task<T> InScope<T>(Func<IServiceProvider,Task<T>> action){await using var scope=scopes.CreateAsyncScope();return await action(scope.ServiceProvider);}
 private static Guid ExportId(Guid op,string owner,ProjectionImportKind kind,string plan)=>new(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{OperationId=op,Owner=owner,Kind=kind,PlanDigest=plan})).AsSpan(0,16));
 private static string Digest<T>(T value)=>RebuildProofs.Digest(JsonSerializer.SerializeToUtf8Bytes(value));
 private static ProjectionRebuildBridgeStepResult Running(State s)=>new("Running",s.Bridge.Phase,null,s.Bridge.Published);
 private static InvalidOperationException Denied(string code)=>new(code);
}
