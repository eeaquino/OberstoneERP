using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Mappers;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

public sealed partial class PartSetupService
{
    internal IQueryable<ItemRevision> Revisions(Guid partId)
    {
        Part(partId);
        return Scoped<ItemRevision>().Where(x => x.CompanyId == scope.CompanyId && x.ItemId == partId);
    }

    internal ItemRevision Revision(Guid partId, Guid id) => Revisions(partId).SingleOrDefault(x => x.Id == id)
        ?? throw new ApiException(404, "RevisionNotFound", "Revision not found.");

    // Called inside the originating HTTP or engineering change transaction.
    internal async Task<RevisionDto> StageRevisionAsync(Item part, ItemRevision revision, CancellationToken ct)
    {
        Change(part);
        await store.SaveChangesAsync(ct);
        await RevisionPublish(revision, part, ct);
        await Publish(part, ct);
        return PartRevisionMapper.ToDto(revision);
    }

    private Task RevisionPublish(ItemRevision revision, Item part, CancellationToken ct) =>
        store.PublishAsync(PartRevisionMapper.ToChangedEvent(revision, part), ct);
}
