using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Mappers;

internal static class PartRevisionMapper
{
    internal static RevisionDto ToDto(ItemRevision revision) => new(
        revision.Id, revision.ItemId, revision.Version, revision.RevisionCode, revision.ChangeDescription,
        revision.Status.ToString(), revision.EffectiveFrom, revision.EffectiveTo, revision.IsDefault,
        revision.ClonedFromRevisionId, revision.ApprovedBy, revision.ApprovedAt, revision.ReleasedAt, revision.Notes);

    internal static OptionDto ToOption(RevisionDto revision)
    {
        var released = revision.Status == nameof(RevisionStatus.Released);
        var reason = !released ? "Revision is not released."
            : revision.EffectiveFrom.HasValue ? null : "Revision effectivity has not been established.";
        return new(revision.Id, revision.RevisionCode, revision.Specification ?? revision.RevisionCode,
            revision.Version, reason is null, reason);
    }

    internal static RevisionReferenceChangedV1 ToChangedEvent(ItemRevision revision, Item part) => new()
    {
        TenantId = revision.TenantId,
        CompanyId = revision.CompanyId,
        Id = revision.Id,
        Version = revision.Version,
        PartId = part.Id,
        PartVersion = part.Version,
        RevisionCode = revision.RevisionCode,
        Status = revision.Status.ToString(),
        Specification = revision.ChangeDescription,
        EffectiveFrom = revision.EffectiveFrom,
        EffectiveTo = revision.EffectiveTo,
        IsDefault = revision.IsDefault,
        ApprovedBy = revision.ApprovedBy,
        ApprovedAt = revision.ApprovedAt is { } approved ? new DateTimeOffset(DateTime.SpecifyKind(approved, DateTimeKind.Utc)) : null,
        ClonedFromRevisionId = revision.ClonedFromRevisionId,
        IsActive = revision.Status != RevisionStatus.Obsolete && !revision.IsDeleted
    };
}
