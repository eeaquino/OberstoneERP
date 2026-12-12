using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public sealed class CostRateListEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateSearch, PageResult<CostRateView>>
{
    public override void Configure() => Get(ManufacturingCostRateService.Root);
    public override async Task HandleAsync(CostRateSearch r, CancellationToken ct) => await Send.OkAsync(await service.Search(r, false, ct), ct);
}
public sealed class CostRateOptionsEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateSearch, PageResult<CostRateView>>
{
    public override void Configure() => Get(ManufacturingCostRateService.Root + "/options");
    public override async Task HandleAsync(CostRateSearch r, CancellationToken ct) => await Send.OkAsync(await service.Search(r, true, ct), ct);
}
public sealed class CostRateDetailEndpoint(ManufacturingCostRateService service) : EndpointWithoutRequest<CostRateView>
{
    public override void Configure() => Get(ManufacturingCostRateService.Root + "/{Id:guid}");
    public override async Task HandleAsync(CancellationToken ct) { var r = await service.Detail(Route<Guid>("Id"), ct); Api.SetEtag(HttpContext, r.Version); await Send.OkAsync(r, ct); }
}
public sealed class CostRateHydrateEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateHydrate, IReadOnlyList<CostRateView>>
{
    public override void Configure() => Post(ManufacturingCostRateService.Root + "/hydrate");
    public override async Task HandleAsync(CostRateHydrate r, CancellationToken ct) => await Send.OkAsync(await service.Hydrate(r.Ids, ct), ct);
}
public sealed class CostRateMetadataEndpoint(ManufacturingCostRateService service) : EndpointWithoutRequest<object>
{
    public override void Configure() => Get(ManufacturingCostRateService.Root + "/metadata");
    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(service.Metadata(), ct);
}
public abstract class CostRateSaveEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateWrite, CostRateView>
{
    protected virtual bool Create => false;
    public override void Configure() { if (Create) Post(ManufacturingCostRateService.Root); else Put(ManufacturingCostRateService.Root + "/{Id:guid}"); }
    public override async Task HandleAsync(CostRateWrite r, CancellationToken ct) { var v = await service.Save(Create ? null : Route<Guid>("Id"), r, HttpContext, ct); Api.SetEtag(HttpContext, v.Version); if (Create) HttpContext.Response.Headers.Location = ManufacturingCostRateService.Root + "/" + v.Id; await Send.ResponseAsync(v, Create ? 201 : 200, ct); }
}
public sealed class CostRateCreateEndpoint(ManufacturingCostRateService s) : CostRateSaveEndpoint(s) { protected override bool Create => true; }
public sealed class CostRateUpdateEndpoint(ManufacturingCostRateService s) : CostRateSaveEndpoint(s);
public abstract class CostRateValidateEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateWrite, CostRateValidation>
{
    protected virtual bool Existing => false;
    public override void Configure() => Post(ManufacturingCostRateService.Root + (Existing ? "/{Id:guid}/validate" : "/validate"));
    public override async Task HandleAsync(CostRateWrite r, CancellationToken ct) => await Send.OkAsync(await service.Validate(r, Existing ? Route<Guid>("Id") : null, ct), ct);
}
public sealed class CostRateCreateValidateEndpoint(ManufacturingCostRateService s) : CostRateValidateEndpoint(s);
public sealed class CostRateExistingValidateEndpoint(ManufacturingCostRateService s) : CostRateValidateEndpoint(s) { protected override bool Existing => true; }
public sealed class CostRateApproveEndpoint(ManufacturingCostRateService service) : EndpointWithoutRequest<CostRateView>
{
    public override void Configure() => Post(ManufacturingCostRateService.Root + "/{Id:guid}/approve");
    public override async Task HandleAsync(CancellationToken ct) { var r = await service.Approve(Route<Guid>("Id"), HttpContext, ct); Api.SetEtag(HttpContext, r.Version); await Send.OkAsync(r, ct); }
}
public abstract class CostRateArchiveEndpoint(ManufacturingCostRateService service) : EndpointWithoutRequest<CostRateView>
{
    protected virtual bool DeleteRoute => false;
    public override void Configure() { if (DeleteRoute) Delete(ManufacturingCostRateService.Root + "/{Id:guid}"); else Post(ManufacturingCostRateService.Root + "/{Id:guid}/archive"); }
    public override async Task HandleAsync(CancellationToken ct) { var r = await service.Archive(Route<Guid>("Id"), HttpContext, ct); Api.SetEtag(HttpContext, r.Version); await Send.OkAsync(r, ct); }
}
public sealed class CostRateArchiveCommandEndpoint(ManufacturingCostRateService s) : CostRateArchiveEndpoint(s);
public sealed class CostRateDeleteEndpoint(ManufacturingCostRateService s) : CostRateArchiveEndpoint(s) { protected override bool DeleteRoute => true; }
public sealed class CostRateCloneEndpoint(ManufacturingCostRateService service) : EndpointWithoutRequest<CostRateView>
{
    public override void Configure() => Post(ManufacturingCostRateService.Root + "/{Id:guid}/clone");
    public override async Task HandleAsync(CancellationToken ct) { var r = await service.Clone(Route<Guid>("Id"), HttpContext, ct); Api.SetEtag(HttpContext, r.Version); HttpContext.Response.Headers.Location = ManufacturingCostRateService.Root + "/" + r.Id; await Send.ResponseAsync(r, 201, ct); }
}
public sealed class CostRateExportEndpoint(ManufacturingCostRateService service) : Endpoint<CostRateExportRequest, object>
{
    public override void Configure() => Post(ManufacturingCostRateService.Root + "/reference-snapshots");
    public override async Task HandleAsync(CostRateExportRequest r, CancellationToken ct) => await Send.OkAsync(new { Published = await service.Export(r.Page, r.PageSize, ct), Page = Api.PageNumber(r.Page), PageSize = Api.PageSize(r.PageSize) }, ct);
}
