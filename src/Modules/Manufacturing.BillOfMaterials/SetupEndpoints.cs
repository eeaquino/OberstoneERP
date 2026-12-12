using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Endpoints;
public sealed class BomListEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.List(request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomOptionsEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomOptionDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/options"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Options(request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomHydrateEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/hydrate"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.List(request,hydrate:true); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomMetadataEndpoint(BomService service):Endpoint<BomSearch,object>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/metadata"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Metadata(); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomGetEndpoint(BomService service):Endpoint<BomSearch,BomDto>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Get(Route<Guid>("id"),HttpContext); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomVersionsEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/versions"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.List(request,service.Get(Route<Guid>("id"),HttpContext).BomFamilyId); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomCreateEndpoint(BomService service):Endpoint<BomSave,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms"); }
 public override async Task HandleAsync(BomSave request,CancellationToken ct){var result=await service.Save(null,request,HttpContext,ct);HttpContext.Response.Headers.Location="/api/v1/manufacturing/boms/"+result.Id; await Send.ResponseAsync(result,201,ct);}
}

public sealed class BomUpdateEndpoint(BomService service):Endpoint<BomSave,BomDto>
{
 public override void Configure(){ Put("/api/v1/manufacturing/boms/{id:guid}"); }
 public override async Task HandleAsync(BomSave request,CancellationToken ct){var result=await service.Save(Route<Guid>("id"),request,HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomDeleteEndpoint(BomService service):Endpoint<BomSearch,BomDto>
{
 public override void Configure(){ Delete("/api/v1/manufacturing/boms/{id:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=await service.Delete(Route<Guid>("id"),null,null,HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomCloneEndpoint(BomService service):Endpoint<BomClone,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/clone"); }
 public override async Task HandleAsync(BomClone request,CancellationToken ct){var result=await service.Clone(Route<Guid>("id"),request,HttpContext,ct);HttpContext.Response.Headers.Location="/api/v1/manufacturing/boms/"+result.Id; await Send.ResponseAsync(result,201,ct);}
}

public sealed class BomCreateVersionEndpoint(BomService service):Endpoint<BomClone,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/versions"); }
 public override async Task HandleAsync(BomClone request,CancellationToken ct){var result=await service.Clone(Route<Guid>("id"),request,HttpContext,ct);HttpContext.Response.Headers.Location="/api/v1/manufacturing/boms/"+result.Id; await Send.ResponseAsync(result,201,ct);}
}

public sealed class BomArchiveEndpoint(BomService service):Endpoint<BomSearch,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/archive"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=await service.Archive(Route<Guid>("id"),HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomValidateEndpoint(BomService service):Endpoint<BomSearch,ValidationResult>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/validate"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Validate(Route<Guid>("id")); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomReleaseEndpoint(BomService service):Endpoint<BomSearch,BomOperationDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/release"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=await service.Release(Route<Guid>("id"),HttpContext,ct);HttpContext.Response.Headers.Location=result.StatusUrl; await Send.ResponseAsync(result,202,ct);}
}

public sealed class BomOperationEndpoint(BomService service):Endpoint<BomSearch,BomOperationDto>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/operations/{id:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Operation(Route<Guid>("id")); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomExplosionEndpoint(BomService service):Endpoint<BomSearch,BomExplosion>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/explosion"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Explosion(Route<Guid>("id"),request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomWhereUsedEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/where-used/{partId:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.WhereUsed(Route<Guid>("partId"),request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomReferencesEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomReferenceDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/references/options"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.ReferenceOptions(request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomReferenceHydrateEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomReferenceDto>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/references/hydrate"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.ReferenceOptions(request,true); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomComponentsEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomComponentSnapshotV1>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/components"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.ChildList(Route<Guid>("id"),null,null,request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomComponentGetEndpoint(BomService service):Endpoint<BomSearch,BomComponentSnapshotV1>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Get(Route<Guid>("id"),HttpContext).Definition.Components.SingleOrDefault(x=>x.Id==Route<Guid>("componentId"))??throw new OberstoneERP.Setup.ApiException(404,"NotFound","Component not found."); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomComponentCreateEndpoint(BomService service):Endpoint<ComponentSave,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/components"); }
 public override async Task HandleAsync(ComponentSave request,CancellationToken ct){var result=await service.SaveComponent(Route<Guid>("id"),null,request,HttpContext,ct); HttpContext.Response.Headers.Location="/api/v1/manufacturing/boms/"+result.Id+"/components/"+result.Definition.Components.Single(x=>x.LineNumber==request.LineNumber).Id;await Send.ResponseAsync(result,201,ct);}
}

public sealed class BomComponentUpdateEndpoint(BomService service):Endpoint<ComponentSave,BomDto>
{
 public override void Configure(){ Put("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}"); }
 public override async Task HandleAsync(ComponentSave request,CancellationToken ct){var result=await service.SaveComponent(Route<Guid>("id"),Route<Guid>("componentId"),request,HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomComponentDeleteEndpoint(BomService service):Endpoint<BomSearch,BomDto>
{
 public override void Configure(){ Delete("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=await service.Delete(Route<Guid>("id"),Route<Guid>("componentId"),null,HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomAlternativesEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomAlternateSnapshotV1>>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.AlternateList(Route<Guid>("id"),Route<Guid>("componentId"),null,request); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomAlternativeGetEndpoint(BomService service):Endpoint<BomSearch,BomAlternateSnapshotV1>
{
 public override void Configure(){ Get("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates/{alternateId:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=service.Get(Route<Guid>("id"),HttpContext).Definition.Components.SingleOrDefault(x=>x.Id==Route<Guid>("componentId"))?.Alternatives.SingleOrDefault(x=>x.Id==Route<Guid>("alternateId"))??throw new OberstoneERP.Setup.ApiException(404,"NotFound","Alternative not found."); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomAlternativeCreateEndpoint(BomService service):Endpoint<AlternateSave,BomDto>
{
 public override void Configure(){ Post("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates"); }
 public override async Task HandleAsync(AlternateSave request,CancellationToken ct){var result=await service.SaveAlternate(Route<Guid>("id"),Route<Guid>("componentId"),null,request,HttpContext,ct);HttpContext.Response.Headers.Location="/api/v1/manufacturing/boms/"+result.Id+"/components/"+Route<Guid>("componentId")+"/alternates/"+result.Definition.Components.Single(x=>x.Id==Route<Guid>("componentId")).Alternatives.Single(x=>x.PartId==request.PartId).Id;await Send.ResponseAsync(result,201,ct);}
}

public sealed class BomAlternativeUpdateEndpoint(BomService service):Endpoint<AlternateSave,BomDto>
{
 public override void Configure(){ Put("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates/{alternateId:guid}"); }
 public override async Task HandleAsync(AlternateSave request,CancellationToken ct){var result=await service.SaveAlternate(Route<Guid>("id"),Route<Guid>("componentId"),Route<Guid>("alternateId"),request,HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

public sealed class BomComponentHydrateEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomComponentSnapshotV1>>
{
 public override void Configure(){Get("/api/v1/manufacturing/boms/{id:guid}/components/hydrate");}
 public override async Task HandleAsync(BomSearch r,CancellationToken ct){service.Get(Route<Guid>("id"),HttpContext);if(r.Ids is null)throw new OberstoneERP.Setup.ApiException(400,"InvalidIds","IDs required.");await Send.ResponseAsync(service.ChildList(Route<Guid>("id"),null,null,r),200,ct);}
}
public sealed class BomComponentOptionsEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomComponentSnapshotV1>>
{
 public override void Configure(){Get("/api/v1/manufacturing/boms/{id:guid}/components/options");}
 public override async Task HandleAsync(BomSearch r,CancellationToken ct){service.Get(Route<Guid>("id"),HttpContext);await Send.ResponseAsync(service.ChildList(Route<Guid>("id"),null,null,r),200,ct);}
}
public sealed class BomAlternateHydrateEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomAlternateSnapshotV1>>
{
 public override void Configure(){Get("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates/hydrate");}
 public override async Task HandleAsync(BomSearch r,CancellationToken ct){service.Get(Route<Guid>("id"),HttpContext);if(r.Ids is null)throw new OberstoneERP.Setup.ApiException(400,"InvalidIds","IDs required.");await Send.ResponseAsync(service.AlternateList(Route<Guid>("id"),Route<Guid>("componentId"),null,r),200,ct);}
}
public sealed class BomAlternateOptionsEndpoint(BomService service):Endpoint<BomSearch,PageResult<BomAlternateSnapshotV1>>
{
 public override void Configure(){Get("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates/options");}
 public override async Task HandleAsync(BomSearch r,CancellationToken ct){service.Get(Route<Guid>("id"),HttpContext);await Send.ResponseAsync(service.AlternateList(Route<Guid>("id"),Route<Guid>("componentId"),null,r),200,ct);}
}
public sealed class BomAlternativeDeleteEndpoint(BomService service):Endpoint<BomSearch,BomDto>
{
 public override void Configure(){ Delete("/api/v1/manufacturing/boms/{id:guid}/components/{componentId:guid}/alternates/{alternateId:guid}"); }
 public override async Task HandleAsync(BomSearch request,CancellationToken ct){var result=await service.Delete(Route<Guid>("id"),Route<Guid>("componentId"),Route<Guid>("alternateId"),HttpContext,ct); await Send.ResponseAsync(result,200,ct);}
}

