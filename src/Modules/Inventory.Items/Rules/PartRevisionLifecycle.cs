using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal enum RevisionAction { Submit, Approve, Reject, ReturnToDraft, Release, Obsolete }

internal sealed class PartRevisionLifecycle(IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
{
    internal static void RequireOpenParent(Item part)
    {
        if (part.SetupStatus == PartSetupStatus.Archived)
            throw new ApiException(409, "Archived", "Archived parent cannot execute revision transitions.");
    }

    internal Task<RevisionDto> TransitionAsync(Item part, ItemRevision revision, RevisionAction action,
        string? reason, CancellationToken ct, Action? onMutationStarting = null)
    {
        RequireOpenParent(part);
        var previous = revision.Status;
        var next = (action, previous) switch
        {
            (RevisionAction.Submit, RevisionStatus.Draft) => RevisionStatus.InReview,
            (RevisionAction.Approve, RevisionStatus.InReview) => RevisionStatus.Approved,
            (RevisionAction.Reject, RevisionStatus.InReview) => RevisionStatus.Rejected,
            (RevisionAction.ReturnToDraft, RevisionStatus.InReview or RevisionStatus.Approved or RevisionStatus.Rejected) => RevisionStatus.Draft,
            (RevisionAction.Release, RevisionStatus.Approved) => RevisionStatus.Released,
            (RevisionAction.Obsolete, RevisionStatus.Released) => RevisionStatus.Obsolete,
            _ => throw new ApiException(409, "InvalidTransition", "Revision transition is not allowed.")
        };
        var transitionReason = action is RevisionAction.Reject or RevisionAction.ReturnToDraft or RevisionAction.Obsolete
            ? Text(reason, "reason", 500, true) : revision.TransitionReason;
        if (next == RevisionStatus.Released) ValidateRelease(part, revision);

        // ECO can record validation failures, but anything after this boundary must roll back.
        onMutationStarting?.Invoke();
        revision.TransitionReason = transitionReason;
        if (next == RevisionStatus.Released)
        {
            revision.ReleasedBy = scope.UserId;
            revision.ReleasedAt = DateTimeOffset.UtcNow;
        }
        if (next == RevisionStatus.Approved)
        {
            revision.ApprovedBy = scope.UserId;
            revision.ApprovedAt = DateTime.UtcNow;
        }
        if (next is RevisionStatus.Draft or RevisionStatus.Rejected)
        {
            revision.ApprovedBy = null;
            revision.ApprovedAt = null;
        }
        revision.Status = next;
        parts.Change(revision);
        var audit = new RevisionTransition
        {
            RevisionId = revision.Id, FromStatus = previous.ToString(), ToStatus = next.ToString(), Reason = reason
        };
        Api.NewEntity(audit, scope);
        store.Add(audit);
        return parts.StageRevisionAsync(part, revision, ct);
    }

    private void ValidateRelease(Item part, ItemRevision revision)
    {
        if (part.ItemType is not (ItemType.Purchased or ItemType.Manufactured or ItemType.Service))
            throw new ApiException(409, "FeatureNotAvailable", "Revision release supports purchased or manufactured parts in this slice.");
        var references = new List<ValidationIssue>();
        parts.Ref(references, scope.CompanyId, "Company", "companyId");
        parts.Ref(references, part.BaseUomId, "Uom", "baseUomId");
        RequireReady(references);
        Error(!parts.Groups.Any(x => x.Id == part.ItemGroupId && x.IsActive), "ReferenceNotReady", "itemGroupId",
            "Active group required for released revision reference.");
        Error(!revision.EffectiveFrom.HasValue, "Required", "effectiveFrom", "Released revision requires effectivity.");
        if (part.ItemType == ItemType.Manufactured) RequireReady(parts.ManufacturingIssues(part, revision));
        if (revision.IsDefault)
            Error(parts.Revisions(part.Id).Any(x => x.Id != revision.Id && x.Status == RevisionStatus.Released && x.IsDefault &&
                (!revision.EffectiveTo.HasValue || !x.EffectiveFrom.HasValue || x.EffectiveFrom < revision.EffectiveTo) &&
                (!x.EffectiveTo.HasValue || !revision.EffectiveFrom.HasValue || revision.EffectiveFrom < x.EffectiveTo)),
                "OverlappingDefaultRevision", "effectiveFrom", "Default intervals overlap.");
    }

    private static void RequireReady(IReadOnlyList<ValidationIssue> issues)
    {
        if (issues.Count > 0) throw new ApiException(422, issues[0].Code, issues[0].Message, issues[0].Field);
    }
}
