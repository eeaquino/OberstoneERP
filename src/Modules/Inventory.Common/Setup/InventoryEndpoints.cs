using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common.Setup;

public abstract class InventoryListEndpoint(InventoryCatalogService service):Endpoint<InventoryQuery,PageResult<InventoryDto>>
{
    protected abstract string Catalog {get;}
    protected virtual bool IsOptions=>false;
    public override void Configure(){Get("/api/v1/"+Catalog+(IsOptions?"/options":""));}
    public override async Task HandleAsync(InventoryQuery r,CancellationToken ct)=>await Send.OkAsync(await service.List(Catalog,r,IsOptions,ct),ct);
}
public abstract class InventoryDetailEndpoint(InventoryCatalogService service):Endpoint<InventoryQuery,InventoryDto>
{
    protected abstract string Catalog {get;}
    public override void Configure(){Get("/api/v1/"+Catalog+"/{Id:guid}");}
    public override async Task HandleAsync(InventoryQuery r,CancellationToken ct){var dto=await service.Get(Catalog,r.Id,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public abstract class InventoryHydrateEndpoint(InventoryCatalogService service):Endpoint<InventoryQuery,List<InventoryDto>>
{
    protected abstract string Catalog {get;}
    public override void Configure(){Post("/api/v1/"+Catalog+"/hydrate");}
    public override async Task HandleAsync(InventoryQuery r,CancellationToken ct)=>await Send.OkAsync(await service.Hydrate(Catalog,r.Ids,ct),ct);
}
public abstract class InventoryMetadataEndpoint(InventoryCatalogService service):EndpointWithoutRequest<object>
{
    protected abstract string Catalog {get;}
    public override void Configure(){Get("/api/v1/"+Catalog+"/metadata");}
    public override async Task HandleAsync(CancellationToken ct)=>await Send.OkAsync(service.Metadata(Catalog),ct);
}
public abstract class InventorySaveEndpoint(InventoryCatalogService service):Endpoint<InventoryWrite,InventoryDto>
{
    protected abstract string Catalog {get;}
    protected virtual bool Create=>false;
    protected virtual bool Archive=>false;
    public override void Configure(){if(Create)Post("/api/v1/"+Catalog);else if(Archive)Delete("/api/v1/"+Catalog+"/{Id:guid}");else Put("/api/v1/"+Catalog+"/{Id:guid}");}
    public override async Task HandleAsync(InventoryWrite r,CancellationToken ct){if(!Create)r.Id=Route<Guid>("Id");var dto=await service.Save(Catalog,r,Create,Archive,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);if(Create)HttpContext.Response.Headers.Location="/api/v1/"+Catalog+"/"+dto.Id;await Send.ResponseAsync(dto,Create?201:200,ct);}
}
