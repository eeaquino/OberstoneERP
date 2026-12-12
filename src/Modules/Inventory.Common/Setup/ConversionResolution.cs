using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common.Setup;
public sealed class ConversionResolveRequest
{
    public Guid BaseUomId {get;set;}
    public Guid TargetUomId {get;set;}
    public Guid? ItemId {get;set;}
    public decimal Quantity {get;set;}=1;
}
public sealed record ConversionResolution(Guid? ConversionId,long? SourceVersion,string Source,bool Inverted,decimal Factor,decimal Quantity,decimal TargetQuantity,decimal RoundedTargetQuantity,int DecimalPlaces,long? PartSourceVersion,DateTimeOffset? PartObservedAt);
public sealed partial class InventoryCatalogService
{
    /// <summary>Administrative conversion preview, no stock/cost changes. Exactly one direct edge; item-specific precedes global.</summary>
    public async Task<ConversionResolution> Resolve(ConversionResolveRequest r,CancellationToken ct)
    {
        Api.RequirePermission(scope,"inventory.uom-conversions.read");
        var from=await Uoms.SingleOrDefaultAsync(x=>x.Id==r.BaseUomId&&x.IsActive&&!x.IsDeleted,ct)??throw new ApiException(422,"UomNotEligible","Active tenant source UOM required.","BaseUomId");
        var to=await Uoms.SingleOrDefaultAsync(x=>x.Id==r.TargetUomId&&x.IsActive&&!x.IsDeleted,ct)??throw new ApiException(422,"UomNotEligible","Active tenant target UOM required.","TargetUomId");
        InventoryPartReference? part=null;
        if(r.ItemId.HasValue){part=await PartRefs.SingleOrDefaultAsync(x=>x.Id==r.ItemId&&x.SetupStatus!="Archived",ct)??throw new ApiException(422,"ReferenceNotReady","Known non-archived part required.","ItemId");}
        if(from.Id==to.Id)return new(null,null,"Identity",false,1,r.Quantity,r.Quantity,decimal.Round(r.Quantity,to.DecimalPlaces,MidpointRounding.ToEven),to.DecimalPlaces,part?.Version,part?.ObservedAt);
        var candidates=await Conversions.Where(x=>((x.BaseUomId==r.BaseUomId&&x.TargetUomId==r.TargetUomId)||(x.TargetUomId==r.BaseUomId&&x.BaseUomId==r.TargetUomId))&&(x.ItemId==null||(r.ItemId.HasValue&&x.ItemId==r.ItemId))).ToListAsync(ct);
        var item=candidates.Where(x=>x.ItemId==r.ItemId&&r.ItemId.HasValue).ToList();var selected=item.Count>0?item:candidates.Where(x=>x.ItemId==null).ToList();
        if(selected.Count==0)throw new ApiException(422,"MissingConversion","No direct conversion is configured. Multi-hop paths are not inferred.");
        if(selected.Count>1)throw new ApiException(409,"AmbiguousConversion","More than one explicit direction exists for the selected scope.");
        var conversion=selected[0];if(!conversion.IsActive||conversion.IsDeleted||conversion.ConversionFactor<=0)throw new ApiException(422,"ConversionNotEligible","The selected explicit conversion is inactive/invalid; no global fallback.");
        var inverted=conversion.BaseUomId!=r.BaseUomId;decimal factor,quantity;
        try{factor=inverted?1m/conversion.ConversionFactor:conversion.ConversionFactor;quantity=checked(r.Quantity*factor);}catch(OverflowException){throw new ApiException(422,"QuantityOverflow","Converted quantity exceeds decimal range.","Quantity");}
        return new(conversion.Id,conversion.Version,conversion.ItemId.HasValue?"Item":"Global",inverted,factor,r.Quantity,quantity,decimal.Round(quantity,to.DecimalPlaces,MidpointRounding.ToEven),to.DecimalPlaces,part?.Version,part?.ObservedAt);
    }
}
public sealed class ResolveUomConversion(InventoryCatalogService service):Endpoint<ConversionResolveRequest,ConversionResolution>
{
    public override void Configure(){Get("/api/v1/uom-conversions/resolve");}
    public override async Task HandleAsync(ConversionResolveRequest r,CancellationToken ct)=>await Send.OkAsync(await service.Resolve(r,ct),ct);
}
