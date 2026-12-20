using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Rules;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items.Commands;

public sealed class ClonePartHandler(
    IModuleStore<InventoryItemsModule> store, IRequestScope scope, PartSetupService parts)
    : Endpoint<ActionSave, PartDto>
{
    private const string PartsRoute = "/api/v1/inventory/parts";

    public override void Configure() => Post(PartsRoute + "/{id:guid}/clone");

    public override async Task HandleAsync(ActionSave request, CancellationToken ct)
    {
        var result = await CloneAsync(Route<Guid>("id"), request, HttpContext, ct);
        Api.SetEtag(HttpContext, result.Version);
        HttpContext.Response.Headers.Location = $"{PartsRoute}/{result.Id}";
        await Send.ResponseAsync(result, 201, ct);
    }

    internal Task<PartDto> CloneAsync(Guid id, ActionSave body, HttpContext context, CancellationToken ct) =>
        store.WriteAsync(async token =>
        {
            Api.RequirePermission(scope, "Inventory.Items.Clone");
            var source = parts.Part(id);
            Api.RequireVersion(context, source.Version);

            // Even archived parts are read-only templates. Only editable master fields carry over.
            var clone = parts.New(new Item { CompanyId = scope.CompanyId });
            PartSaveRules.Apply(parts, clone, new PartSave(
                body.Code ?? "", source.Name, source.ItemGroupId, source.BaseUomId, source.ProductFamilyId,
                source.Description, source.SearchKeywords, source.ItemType.ToString(), source.ProductType.ToString(),
                source.PurchaseUomId, source.SalesUomId, source.ProductionUomId, source.SerialTracking.ToString(),
                source.LotTracking.ToString(), source.RevisionControl.ToString(), source.IsShelfLifeControlled,
                source.ShelfLifeDays, source.MinimumOrderQuantity, source.OrderMultipleQuantity,
                source.ProcurementLeadTimeDays, source.NetWeight, source.GrossWeight, source.Volume,
                source.CommodityCode, source.CountryOfOrigin, source.DangerousGoodsCode));
            store.Add(clone);
            await store.SaveChangesAsync(token);
            await parts.Publish(clone, token);
            return parts.Dto(clone);
        }, ct);
}
