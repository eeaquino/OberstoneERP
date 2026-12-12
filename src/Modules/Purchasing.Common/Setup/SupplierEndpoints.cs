using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
public abstract class SupplierListEndpoint(SupplierCatalogService s):Endpoint<SupplierQuery,PageResult<SupplierDto>>
{protected abstract string Catalog{get;}protected virtual bool IsOptions=>false;public override void Configure()=>Get("/api/v1/"+Catalog+(IsOptions?"/options":""));public override async Task HandleAsync(SupplierQuery r,CancellationToken ct)=>await Send.OkAsync(await s.List(Catalog,r,IsOptions,ct),ct);}
public abstract class SupplierDetailEndpoint(SupplierCatalogService s):Endpoint<SupplierQuery,SupplierDto>
{protected abstract string Catalog{get;}public override void Configure()=>Get("/api/v1/"+Catalog+"/{Id:guid}");public override async Task HandleAsync(SupplierQuery r,CancellationToken ct){var dto=await s.Get(Catalog,Route<Guid>("Id"),ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}}
public abstract class SupplierHydrateEndpoint(SupplierCatalogService s):Endpoint<SupplierQuery,List<SupplierDto>>
{protected abstract string Catalog{get;}public override void Configure()=>Post("/api/v1/"+Catalog+"/hydrate");public override async Task HandleAsync(SupplierQuery r,CancellationToken ct)=>await Send.OkAsync(await s.Hydrate(Catalog,r.Ids,ct),ct);}
public abstract class SupplierMetadataEndpoint(SupplierCatalogService s):EndpointWithoutRequest<object>
{protected abstract string Catalog{get;}public override void Configure()=>Get("/api/v1/"+Catalog+"/metadata");public override async Task HandleAsync(CancellationToken ct)=>await Send.OkAsync(s.Metadata(Catalog),ct);}
public abstract class SupplierWriteEndpoint<T>(SupplierCatalogService s):Endpoint<T,SupplierDto> where T:SupplierWrite
{protected abstract string Catalog{get;}protected virtual string Action=>"update";public override void Configure(){if(Action=="create")Post("/api/v1/"+Catalog);else Put("/api/v1/"+Catalog+"/{Id:guid}");}public override async Task HandleAsync(T r,CancellationToken ct){if(Action!="create")r.Id=Route<Guid>("Id");var dto=await s.Save(Catalog,r,Action,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);if(Action=="create")HttpContext.Response.Headers.Location="/api/v1/"+Catalog+"/"+dto.Id;await Send.ResponseAsync(dto,Action=="create"?201:200,ct);}}
public abstract class SupplierCommandEndpoint(SupplierCatalogService s):EndpointWithoutRequest<SupplierDto>
{protected abstract string Catalog{get;}protected virtual string Action=>"approve";public override void Configure(){if(Action=="archive")Delete("/api/v1/"+Catalog+"/{Id:guid}");else Post("/api/v1/"+Catalog+"/{Id:guid}/approve");}public override async Task HandleAsync(CancellationToken ct){var dto=await s.Save(Catalog,new SupplierWrite{Id=Route<Guid>("Id")},Action,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}}
public sealed class SupplierList(SupplierCatalogService s):SupplierListEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierOptions(SupplierCatalogService s):SupplierListEndpoint(s){protected override string Catalog=>"suppliers";protected override bool IsOptions=>true;}
public sealed class SupplierDetail(SupplierCatalogService s):SupplierDetailEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierHydrate(SupplierCatalogService s):SupplierHydrateEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierMetadata(SupplierCatalogService s):SupplierMetadataEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierCreate(SupplierCatalogService s):SupplierWriteEndpoint<SupplierWrite>(s){protected override string Catalog=>"suppliers";protected override string Action=>"create";}
public sealed class SupplierUpdate(SupplierCatalogService s):SupplierWriteEndpoint<SupplierWrite>(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierApprove(SupplierCatalogService s):SupplierCommandEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierArchive(SupplierCatalogService s):SupplierCommandEndpoint(s){protected override string Catalog=>"suppliers";protected override string Action=>"archive";}
public sealed class SupplierServiceList(SupplierCatalogService s):SupplierListEndpoint(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceOptions(SupplierCatalogService s):SupplierListEndpoint(s){protected override string Catalog=>"supplier-services";protected override bool IsOptions=>true;}
public sealed class SupplierServiceDetail(SupplierCatalogService s):SupplierDetailEndpoint(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceHydrate(SupplierCatalogService s):SupplierHydrateEndpoint(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceMetadata(SupplierCatalogService s):SupplierMetadataEndpoint(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceCreate(SupplierCatalogService s):SupplierWriteEndpoint<SupplierServiceWrite>(s){protected override string Catalog=>"supplier-services";protected override string Action=>"create";}
public sealed class SupplierServiceUpdate(SupplierCatalogService s):SupplierWriteEndpoint<SupplierServiceWrite>(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceApprove(SupplierCatalogService s):SupplierCommandEndpoint(s){protected override string Catalog=>"supplier-services";}
public sealed class SupplierServiceArchive(SupplierCatalogService s):SupplierCommandEndpoint(s){protected override string Catalog=>"supplier-services";protected override string Action=>"archive";}
