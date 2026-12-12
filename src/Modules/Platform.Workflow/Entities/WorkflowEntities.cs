namespace OberstoneERP.Modules.Platform.Workflow.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class WorkflowDefinition : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public string? Description { get; set; }
    // Definition version, distinct from the provider-neutral concurrency token.
    public new int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// When the workflow is triggered. Migrated from Finance.Common.ApprovalWorkflow.
    /// </summary>
    public WorkflowTrigger Trigger { get; set; } = WorkflowTrigger.OnSubmit;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<WorkflowStep> Steps { get; set; } = [];
    public virtual ICollection<WorkflowInstance> Instances { get; set; } = [];
}

/// <summary>
/// Defines when a workflow instance is created.
/// Migrated from Finance.Common.ApprovalWorkflowTrigger.
/// </summary>
public enum WorkflowTrigger
{
    OnSubmit = 0,
    OnStatusChange = 1,
    OnAmountThreshold = 2,
    Manual = 3
}

public class WorkflowStep : BaseEntity
{
    public Guid WorkflowDefinitionId { get; set; }
    public Guid CompanyId { get; set; }
    public int Sequence { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Determines how approvers are evaluated for this step.
    /// Migrated from Finance.Common.ApprovalStepType.
    /// </summary>
    public WorkflowStepType StepType { get; set; } = WorkflowStepType.AnyApprover;
    public Guid? ApproverRoleId { get; set; }
    public Guid? ApproverUserId { get; set; }
    /// <summary>
    /// If set, this step is only required when the entity amount exceeds this threshold.
    /// Migrated from Finance.Common.ApprovalStep.
    /// </summary>
    public decimal? AmountThreshold { get; set; }
    public int TimeoutHours { get; set; } = 48;
    public bool IsEscalationEnabled { get; set; }
    public Guid? EscalateToRoleId { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual WorkflowDefinition WorkflowDefinition { get; set; } = null!;
}

/// <summary>
/// Defines how approvers within a step are evaluated.
/// Migrated from Finance.Common.ApprovalStepType.
/// </summary>
public enum WorkflowStepType
{
    AnyApprover = 0,
    AllApprovers = 1,
    SpecificUser = 2,
    Role = 3,
    Manager = 4
}

public class WorkflowInstance : BaseEntity
{
    public Guid WorkflowDefinitionId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid EntityId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public WorkflowStatus Status { get; set; } = WorkflowStatus.InProgress;
    public int CurrentStep { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual WorkflowDefinition WorkflowDefinition { get; set; } = null!;
    public virtual ICollection<Approval> Approvals { get; set; } = [];
}

public class Approval : BaseEntity
{
    public Guid WorkflowInstanceId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? ApproverId { get; set; }
    public int StepNumber { get; set; }
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    /// <summary>
    /// When the approval task was assigned to the approver.
    /// Migrated from Finance.Common.ApprovalTask.
    /// </summary>
    public DateTime? AssignedAt { get; set; }
    public DateTime? ActionDate { get; set; }
    /// <summary>
    /// When the approval was completed (approved, rejected, or returned).
    /// Migrated from Finance.Common.ApprovalTask.
    /// </summary>
    public DateTime? CompletedAt { get; set; }
    /// <summary>
    /// Deadline for this approval. Migrated from Finance.Common.ApprovalTask.
    /// </summary>
    public DateTime? TimeoutAt { get; set; }
    public string? Comments { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual WorkflowInstance WorkflowInstance { get; set; } = null!;
}

public enum WorkflowStatus { InProgress = 0, Approved = 1, Rejected = 2, Cancelled = 3 }
public enum ApprovalStatus { Pending = 0, Approved = 1, Rejected = 2, Delegated = 3, ReturnedForRevision = 4 }
