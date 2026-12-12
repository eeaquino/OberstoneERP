using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public enum ProjectionRebuildBridgePhase
{
 Enrolled, Preflight, PrepareEpoch, FenceDrain, AuthoritativeFreeze, InitialReplay, AuthoritativeImport,
 DerivedCatalogs, DerivedAccountingEngineering, DerivedCosting, PrepareCanonical, Publish,
 FinalDrain, FinalCatchUp, FinalVerify, Release, Completed, Aborting, Cancelled
}

/// <summary>ROOT scheduling/checkpoint state, not a source, canonical, progress, release or success proof.</summary>
public sealed class ProjectionRebuildBridgeState
{
 private ProjectionRebuildBridgeState() { }
 public Guid OperationId { get; private set; }
 public int ProtocolVersion { get; private set; } = 2;
 public Guid TenantId { get; private set; }
 public Guid OldGeneration { get; private set; }
 public Guid NewGeneration { get; private set; }
 public string ParticipantsJson { get; private set; } = "[]";
 public string ParticipantManifestDigest { get; private set; } = "";
 public string SourceManifestDigest { get; private set; } = "";
 public string ConsumerManifestDigest { get; private set; } = "";
 public string PlanDigest { get; private set; } = "";
 public ProjectionRebuildBridgePhase Phase { get; set; } = ProjectionRebuildBridgePhase.Enrolled;
 public long Version { get; set; } = 1;
 // Null means not captured. Zero may be a genuine authenticated empty-log head.
 public long? FrozenH0 { get; set; }
 public long? PreparedHead { get; set; }
 public long? FinalHead { get; set; }
 public string? InitialDrainDigest { get; set; }
 public string? FinalDrainDigest { get; set; }
 public string? FinalVerificationDigest { get; set; }
 public bool Published { get; set; }
 public bool AbortRequested { get; set; }
 public string? SafeErrorCode { get; set; }

 public static ProjectionRebuildBridgeState Enroll(ProjectionRebuildOperation operation, Guid oldGeneration,
  IReadOnlyCollection<ProjectionParticipant> participants, string sourceManifestDigest, string consumerManifestDigest, string planDigest)
 {
  ArgumentNullException.ThrowIfNull(operation);ArgumentNullException.ThrowIfNull(participants);
  if(operation.Id==Guid.Empty || operation.TenantId==Guid.Empty || operation.Generation==Guid.Empty || operation.Generation==ProjectionGenerations.Legacy || oldGeneration==Guid.Empty || oldGeneration==operation.Generation ||
   operation.Mode!=RebuildMode.TenantGlobalCatalog || !RebuildProofs.IsDigest(sourceManifestDigest) || !RebuildProofs.IsDigest(consumerManifestDigest) || !RebuildProofs.IsDigest(planDigest) ||
   participants.Count!=SetupComposition.Owners.Length || !participants.Select(x=>x.Owner).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(SetupComposition.Owners.OrderBy(x=>x,StringComparer.Ordinal)))
   throw new InvalidOperationException("RebuildBridgeEnrollmentInvalid");
  foreach(var participant in participants)
  {
   participant.Validate();
   if(participant.SourceOnly!=(participant.Owner=="Finance.Common"))throw new InvalidOperationException("RebuildBridgeParticipantKindInvalid");
  }
  var json=JsonSerializer.Serialize(participants.OrderBy(x=>x.Owner,StringComparer.Ordinal));
  return new(){OperationId=operation.Id,TenantId=operation.TenantId,OldGeneration=oldGeneration,NewGeneration=operation.Generation,
   ParticipantsJson=json,ParticipantManifestDigest=RebuildProofs.Digest(System.Text.Encoding.UTF8.GetBytes(json)),
   SourceManifestDigest=sourceManifestDigest,ConsumerManifestDigest=consumerManifestDigest,PlanDigest=planDigest};
 }
}

/// <summary>ROOT owner scheduling references only; verify immutable seals/replay/progress rows before advancing work.</summary>
public sealed class ProjectionRebuildBridgeOwnerWork
{
 public Guid OperationId { get; set; }
 public string Owner { get; set; } = "";
 public string ParticipantManifestDigest { get; set; } = "";
 public string SourceManifestDigest { get; set; } = "";
 public string ConsumerManifestDigest { get; set; } = "";
 public bool SourceOnly { get; set; }
 public ProjectionRebuildBridgePhase Phase { get; set; }
 public Guid? AuthoritativeExportId { get; set; }
 public Guid? DerivedExportId { get; set; }
 public Guid? DatasetId { get; set; }
 public Guid? ReplayProgressId { get; set; }
 public ProjectionReplayPhase? ReplayPhase { get; set; }
 public Guid? ReplayExportId { get; set; }
 public long? StartAfter { get; set; }
 public long? RequiredHead { get; set; }
 public long SchedulingCursor { get; set; }
 public string? ReferencedProofDigest { get; set; }
 public bool Prepared { get; set; }
 public bool FinalVerified { get; set; }
 public long Version { get; set; } = 1;
}

public static class ProjectionRebuildBridgeModel
{
 public static ModelBuilder AddProjectionRebuildBridgeEntities(this ModelBuilder model)
 {
  model.Entity<ProjectionRebuildBridgeState>(b=>
  {
   b.ToTable("__Setup_ProjectionRebuildBridgeState");b.HasKey(x=>x.OperationId);b.Property(x=>x.OperationId).ValueGeneratedNever();b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
   b.Property(x=>x.ParticipantsJson).HasMaxLength(32768).IsRequired();
   foreach(var name in new[]{nameof(ProjectionRebuildBridgeState.ParticipantManifestDigest),nameof(ProjectionRebuildBridgeState.SourceManifestDigest),nameof(ProjectionRebuildBridgeState.ConsumerManifestDigest),nameof(ProjectionRebuildBridgeState.PlanDigest)})b.Property<string>(name).HasMaxLength(64).IsRequired().IsConcurrencyToken();
   foreach(var name in new[]{nameof(ProjectionRebuildBridgeState.InitialDrainDigest),nameof(ProjectionRebuildBridgeState.FinalDrainDigest),nameof(ProjectionRebuildBridgeState.FinalVerificationDigest)})b.Property<string>(name).HasMaxLength(64);
   b.Property(x=>x.SafeErrorCode).HasMaxLength(128);b.HasIndex(x=>new{x.TenantId,x.NewGeneration}).IsUnique();
   b.HasOne<ProjectionRebuildOperation>().WithOne().HasForeignKey<ProjectionRebuildBridgeState>(x=>x.OperationId).OnDelete(DeleteBehavior.Restrict);
  });
  model.Entity<ProjectionRebuildBridgeOwnerWork>(b=>
  {
   b.ToTable("__Setup_ProjectionRebuildBridgeOwnerWork");b.HasKey(x=>new{x.OperationId,x.Owner});b.Property(x=>x.Owner).HasMaxLength(120).IsRequired();b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
   foreach(var name in new[]{nameof(ProjectionRebuildBridgeOwnerWork.ParticipantManifestDigest),nameof(ProjectionRebuildBridgeOwnerWork.SourceManifestDigest),nameof(ProjectionRebuildBridgeOwnerWork.ConsumerManifestDigest)})b.Property<string>(name).HasMaxLength(64).IsRequired();
   b.Property(x=>x.ReferencedProofDigest).HasMaxLength(64);b.HasOne<ProjectionRebuildBridgeState>().WithMany().HasForeignKey(x=>x.OperationId).OnDelete(DeleteBehavior.Restrict);
  });
  return model;
 }
}
