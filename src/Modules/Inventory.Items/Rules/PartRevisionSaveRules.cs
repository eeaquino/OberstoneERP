using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;
using static OberstoneERP.Modules.Inventory.Items.PartSetupService;

namespace OberstoneERP.Modules.Inventory.Items.Rules;

internal static class PartRevisionSaveRules
{
    internal static void Apply(IModuleStore<InventoryItemsModule> store, ItemRevision revision, RevisionSave body)
    {
        Error(revision.Status != RevisionStatus.Draft, "ImmutableRevision", "status", "Only draft specifications are editable.");
        var code = Code(body.RevisionCode, "revisionCode");
        Error(store.Query<ItemRevision>().Any(x => x.TenantId == revision.TenantId && x.CompanyId == revision.CompanyId &&
            x.ItemId == revision.ItemId && x.Id != revision.Id && x.RevisionCode.ToUpper() == code),
            "DuplicateRevisionCode", "revisionCode", "Revision code reserved.");
        Error(body.EffectiveFrom.HasValue && body.EffectiveTo.HasValue && body.EffectiveTo <= body.EffectiveFrom,
            "InvalidInterval", "effectiveTo", "End must be after start (exclusive).");
        revision.RevisionCode = code;
        revision.ChangeDescription = Text(body.Specification, "specification", 1000);
        revision.Notes = Text(body.Notes, "notes", 2000);
        revision.EffectiveFrom = body.EffectiveFrom;
        revision.EffectiveTo = body.EffectiveTo;
        revision.IsDefault = body.IsDefault;
    }
}
