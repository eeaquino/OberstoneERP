using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>ROOT-minted capability. No public constructor, init setter, record clone or HTTP-created scope.</summary>
public sealed class ProjectionRebuildWorkerLease
{
 internal ProjectionRebuildWorkerLease(Guid operationId,Guid tenantId,Guid newGeneration,long claimNumber,Guid leaseOwner,string planDigest)
 {OperationId=operationId;TenantId=tenantId;NewGeneration=newGeneration;ClaimNumber=claimNumber;LeaseOwner=leaseOwner;PlanDigest=planDigest;}
 public Guid OperationId{get;}
 public Guid TenantId{get;}
 public Guid NewGeneration{get;}
 public long ClaimNumber{get;}
 public Guid LeaseOwner{get;}
 public string PlanDigest{get;}
}

/// <summary>Call inside EVERY effect/proof transaction, not as a preflight or a capability flag.</summary>
public interface IProjectionRebuildLeaseGuard
{
 Task AssertAsync(DbContext transactionalDb,ProjectionRebuildWorkerLease lease,CancellationToken ct=default);
}

/// <summary>
/// Locks the actual operation row through the caller's Serializable commit. Conditional no-op writes
/// never advance operation versions/claims, renew leases, publish, release gates or certify progress.
/// </summary>
public sealed class ProjectionRebuildWorkerLeaseGuard:IProjectionRebuildLeaseGuard
{
 internal async Task<ProjectionRebuildWorkerLease> MintAsync(DbContext transactionalDb,Guid operationId,Guid leaseOwner,long claimNumber,CancellationToken ct=default)
 {
  var db=RequireTransaction(transactionalDb);Identity(operationId,leaseOwner,claimNumber);
  var operation=await LockAndReload(db,operationId,ct);MatchLive(operation,leaseOwner,claimNumber);
  var plan=await Plan(db,operation,ct);
  return new(operation.Id,operation.TenantId,operation.Generation,operation.ClaimNumber,operation.LeaseOwner!.Value,plan.PlanDigest);
 }
 public async Task AssertAsync(DbContext transactionalDb,ProjectionRebuildWorkerLease lease,CancellationToken ct=default)
 {
  ArgumentNullException.ThrowIfNull(lease);var db=RequireTransaction(transactionalDb);Identity(lease.OperationId,lease.LeaseOwner,lease.ClaimNumber);
  var operation=await LockAndReload(db,lease.OperationId,ct);MatchLive(operation,lease.LeaseOwner,lease.ClaimNumber);
  if(operation.TenantId!=lease.TenantId || operation.Generation!=lease.NewGeneration)throw Denied("RebuildWorkerLeaseBindingMismatch");
  var plan=await Plan(db,operation,ct);if(plan.PlanDigest!=lease.PlanDigest)throw Denied("RebuildWorkerLeasePlanMismatch");
 }
 private static OberstoneDbContext RequireTransaction(DbContext db)
 {
  if(db is not OberstoneDbContext actual)throw Denied("RebuildWorkerLeaseActualRootContextRequired");
  var transaction=actual.Database.CurrentTransaction??throw Denied("RebuildWorkerLeaseTransactionRequired");
  if(transaction.GetDbTransaction().IsolationLevel!=IsolationLevel.Serializable)throw Denied("RebuildWorkerLeaseSerializableRequired");
  return actual;
 }
 private static void Identity(Guid operationId,Guid leaseOwner,long claimNumber)
 {if(operationId==Guid.Empty || leaseOwner==Guid.Empty || claimNumber<=0)throw Denied("RebuildWorkerLeaseIdentityInvalid");}
 private static async Task<ProjectionRebuildOperation> LockAndReload(OberstoneDbContext db,Guid operationId,CancellationToken ct)
 {
  var version=await db.Set<ProjectionRebuildOperation>().AsNoTracking().Where(x=>x.Id==operationId).Select(x=>(long?)x.Version).SingleOrDefaultAsync(ct);
  if(version is null)throw Denied("RebuildWorkerLeaseOperationMissing");
  // Provider-portable conditional UPDATE establishes the write lock until caller commit/rollback.
  var locked=await db.Set<ProjectionRebuildOperation>().Where(x=>x.Id==operationId && x.Version==version.Value)
   .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.LeaseUntilUtcTicks,x=>x.LeaseUntilUtcTicks),ct);
  if(locked!=1)throw Denied("RebuildWorkerLeaseConcurrentOperationChange");
  return await db.Set<ProjectionRebuildOperation>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==operationId,ct)??throw Denied("RebuildWorkerLeaseOperationMissing");
 }
 private static void MatchLive(ProjectionRebuildOperation operation,Guid leaseOwner,long claimNumber)
 {
  if(operation.ClaimNumber!=claimNumber || operation.LeaseOwner!=leaseOwner)throw Denied("RebuildWorkerLeaseStaleClaim");
  if(operation.LeaseUntilUtcTicks<=DateTime.UtcNow.Ticks)throw Denied("RebuildWorkerLeaseExpired");
  if(operation.TenantId==Guid.Empty || operation.Generation==Guid.Empty || operation.Generation==ProjectionGenerations.Legacy || operation.Mode!=RebuildMode.TenantGlobalCatalog ||
   operation.State!="Running")throw Denied("RebuildWorkerLeaseBindingInvalid");
 }
 private static async Task<ProjectionRebuildBridgeState> Plan(OberstoneDbContext db,ProjectionRebuildOperation operation,CancellationToken ct)
 {
  var plan=await db.Set<ProjectionRebuildBridgeState>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==operation.Id,ct)??throw Denied("RebuildWorkerLeasePlanMissing");
  if(plan.ProtocolVersion!=2 || plan.TenantId!=operation.TenantId || plan.NewGeneration!=operation.Generation || plan.OldGeneration==Guid.Empty || plan.OldGeneration==plan.NewGeneration ||
   !RebuildProofs.IsDigest(plan.PlanDigest) || !RebuildProofs.IsDigest(plan.SourceManifestDigest) || !RebuildProofs.IsDigest(plan.ConsumerManifestDigest) ||
   plan.ParticipantManifestDigest!=RebuildProofs.Digest(Encoding.UTF8.GetBytes(plan.ParticipantsJson)) || !Enum.IsDefined(plan.Phase) || plan.Phase is ProjectionRebuildBridgePhase.Completed or ProjectionRebuildBridgePhase.Cancelled)
   throw Denied("RebuildWorkerLeasePlanInvalid");
  ProjectionParticipant[] participants;
  try{participants=JsonSerializer.Deserialize<ProjectionParticipant[]>(plan.ParticipantsJson)??throw Denied("RebuildWorkerLeasePlanInvalid");}
  catch(JsonException){throw Denied("RebuildWorkerLeasePlanInvalid");}
  if(participants.Length!=SetupComposition.Owners.Length || !participants.Select(x=>x.Owner).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(SetupComposition.Owners.OrderBy(x=>x,StringComparer.Ordinal)))throw Denied("RebuildWorkerLeasePlanInvalid");
  foreach(var participant in participants)
  {
   participant.Validate();if(participant.SourceOnly!=(participant.Owner=="Finance.Common"))throw Denied("RebuildWorkerLeasePlanInvalid");
  }
  return plan;
 }
 private static InvalidOperationException Denied(string code)=>new(code);
}
