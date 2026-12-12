using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Common.Setup;

public abstract class ScopeListEndpoint(ScopeCatalogService service) : Endpoint<ScopeQuery,PageResult<ScopeDto>>
{
    protected abstract string Catalog {get;}
    protected virtual bool IsOptions => false;
    public override void Configure() {Get("/api/v1/"+Catalog+(IsOptions?"/options":""));}
    public override async Task HandleAsync(ScopeQuery r,CancellationToken ct) => await Send.OkAsync(await service.List(Catalog,r,IsOptions,ct),ct);
}
public abstract class ScopeDetailEndpoint(ScopeCatalogService service) : Endpoint<ScopeQuery,ScopeDto>
{
    protected abstract string Catalog {get;}
    public override void Configure() {Get("/api/v1/"+Catalog+"/{Id:guid}");}
    public override async Task HandleAsync(ScopeQuery r,CancellationToken ct) {var dto=await service.Get(Catalog,r.Id,ct);Api.SetEtag(HttpContext,dto.Version);await Send.OkAsync(dto,ct);}
}
public abstract class ScopeHydrateEndpoint(ScopeCatalogService service) : Endpoint<ScopeQuery,List<ScopeDto>>
{
    protected abstract string Catalog {get;}
    public override void Configure() {Post("/api/v1/"+Catalog+"/hydrate");}
    public override async Task HandleAsync(ScopeQuery r,CancellationToken ct) => await Send.OkAsync(await service.Hydrate(Catalog,r.Ids,ct),ct);
}
public abstract class ScopeMetadataEndpoint(ScopeCatalogService service) : EndpointWithoutRequest<object>
{
    protected abstract string Catalog {get;}
    public override void Configure() {Get("/api/v1/"+Catalog+"/metadata");}
    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(service.Metadata(Catalog),ct);
}
public abstract class ScopeSaveEndpoint(ScopeCatalogService service) : Endpoint<ScopeWrite,ScopeDto>
{
    protected abstract string Catalog {get;}
    protected virtual bool Create=>false;
    protected virtual bool Archive=>false;
    public override void Configure() {if(Create)Post("/api/v1/"+Catalog);else if(Archive)Delete("/api/v1/"+Catalog+"/{Id:guid}");else Put("/api/v1/"+Catalog+"/{Id:guid}");}
    public override async Task HandleAsync(ScopeWrite r,CancellationToken ct) {if(!Create)r.Id=Route<Guid>("Id"); var dto=await service.Save(Catalog,r,Create,Archive,HttpContext,ct);Api.SetEtag(HttpContext,dto.Version);if(Create)HttpContext.Response.Headers.Location="/api/v1/"+Catalog+"/"+dto.Id;await Send.ResponseAsync(dto,Create?201:200,ct);}
}
public sealed class CompanyList(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"companies";}
public sealed class CompanyIsOptions(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"companies";protected override bool IsOptions=>true;}
public sealed class CompanyDetail(ScopeCatalogService s):ScopeDetailEndpoint(s){protected override string Catalog=>"companies";}
public sealed class CompanyHydrate(ScopeCatalogService s):ScopeHydrateEndpoint(s){protected override string Catalog=>"companies";}
public sealed class CompanyMetadata(ScopeCatalogService s):ScopeMetadataEndpoint(s){protected override string Catalog=>"companies";}
public sealed class CompanyCreate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"companies";protected override bool Create=>true;}
public sealed class CompanyUpdate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"companies";}
public sealed class CompanyArchive(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"companies";protected override bool Archive=>true;}
public sealed class SiteList(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"sites";}
public sealed class SiteIsOptions(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"sites";protected override bool IsOptions=>true;}
public sealed class SiteDetail(ScopeCatalogService s):ScopeDetailEndpoint(s){protected override string Catalog=>"sites";}
public sealed class SiteHydrate(ScopeCatalogService s):ScopeHydrateEndpoint(s){protected override string Catalog=>"sites";}
public sealed class SiteMetadata(ScopeCatalogService s):ScopeMetadataEndpoint(s){protected override string Catalog=>"sites";}
public sealed class SiteCreate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"sites";protected override bool Create=>true;}
public sealed class SiteUpdate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"sites";}
public sealed class SiteArchive(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"sites";protected override bool Archive=>true;}
