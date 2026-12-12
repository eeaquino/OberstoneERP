using FastEndpoints;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

public abstract class CatalogListEndpoint<T>(ManufacturingCatalogService service) : Endpoint<CatalogSearch, PageResult<CatalogOption>> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    protected virtual bool IsOptions => false;
    public override void Configure() => Get("/api/v1/" + Catalog + (IsOptions ? "/options" : ""));
    public override async Task HandleAsync(CatalogSearch r, CancellationToken ct) => await Send.OkAsync(await service.Search<T>(r, IsOptions, ct), ct);
}
public abstract class CatalogDetailEndpoint<T>(ManufacturingCatalogService service) : EndpointWithoutRequest<CatalogView> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    public override void Configure() => Get("/api/v1/" + Catalog + "/{Id:guid}");
    public override async Task HandleAsync(CancellationToken ct) { var dto = await service.Detail<T>(Route<Guid>("Id"), ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public abstract class CatalogHydrateEndpoint<T>(ManufacturingCatalogService service) : Endpoint<CatalogHydrate, IReadOnlyList<CatalogOption>> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    public override void Configure() => Post("/api/v1/" + Catalog + "/hydrate");
    public override async Task HandleAsync(CatalogHydrate r, CancellationToken ct) => await Send.OkAsync(await service.Hydrate<T>(r.Ids, ct), ct);
}
public abstract class CatalogSaveEndpoint<T>(ManufacturingCatalogService service) : Endpoint<CatalogWrite, CatalogView> where T : BaseEntity, new()
{
    protected abstract string Catalog { get; }
    protected virtual bool Create => false;
    public override void Configure() { if (Create) Post("/api/v1/" + Catalog); else Put("/api/v1/" + Catalog + "/{Id:guid}"); }
    public override async Task HandleAsync(CatalogWrite r, CancellationToken ct) { var dto = await service.Save<T>(Create ? null : Route<Guid>("Id"), r, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); if (Create) HttpContext.Response.Headers.Location = "/api/v1/" + Catalog + "/" + dto.Id; await Send.ResponseAsync(dto, Create ? 201 : 200, ct); }
}
public abstract class CatalogDeactivateEndpoint<T>(ManufacturingCatalogService service) : EndpointWithoutRequest<CatalogView> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    public override void Configure() => Post("/api/v1/" + Catalog + "/{Id:guid}/deactivate");
    public override async Task HandleAsync(CancellationToken ct) { var dto = await service.Deactivate<T>(Route<Guid>("Id"), HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public abstract class CatalogMetadataEndpoint<T>(ManufacturingCatalogService service) : EndpointWithoutRequest<object> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    public override void Configure() => Get("/api/v1/" + Catalog + "/metadata");
    public override async Task HandleAsync(CancellationToken ct) => await Send.OkAsync(service.Metadata<T>(Catalog), ct);
}
public abstract class CatalogValidateEndpoint<T>(ManufacturingCatalogService service) : Endpoint<CatalogWrite, ValidationResult> where T : BaseEntity, new()
{
    protected abstract string Catalog { get; }
    protected virtual bool Existing => false;
    public override void Configure() => Post("/api/v1/" + Catalog + (Existing ? "/{Id:guid}/validate" : "/validate"));
    public override async Task HandleAsync(CatalogWrite r, CancellationToken ct) => await Send.OkAsync(await service.Validate<T>(r, ct, Existing ? Route<Guid>("Id") : null), ct);
}
public sealed class CatalogExportRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; }
public abstract class CatalogExportEndpoint<T>(ManufacturingCatalogService service) : Endpoint<CatalogExportRequest, object> where T : BaseEntity
{
    protected abstract string Catalog { get; }
    public override void Configure() => Post("/api/v1/" + Catalog + "/reference-snapshots");
    public override async Task HandleAsync(CatalogExportRequest r, CancellationToken ct) => await Send.OkAsync(new { Published = await service.Export<T>(r.Page, r.PageSize, ct), r.Page, PageSize = Api.PageSize(r.PageSize) }, ct);
}
public sealed class ResourceMembershipsEndpoint(ManufacturingCatalogService service) : Endpoint<MembershipsWrite, CatalogView>
{
    public override void Configure() => Put("/api/v1/resources/{Id:guid}/group-memberships");
    public override async Task HandleAsync(MembershipsWrite r, CancellationToken ct) { var dto = await service.Memberships(Route<Guid>("Id"), r.Items, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public sealed class ResourceCapabilitiesEndpoint(ManufacturingCatalogService service) : Endpoint<CapabilitiesWrite, CatalogView>
{
    public override void Configure() => Put("/api/v1/resources/{Id:guid}/capabilities");
    public override async Task HandleAsync(CapabilitiesWrite r, CancellationToken ct) { var dto = await service.CapabilityAssignments(Route<Guid>("Id"), r.Items, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public sealed class CalendarShiftsEndpoint(ManufacturingCatalogService service) : Endpoint<ShiftsWrite, CatalogView>
{
    public override void Configure() => Put("/api/v1/manufacturing-calendars/{Id:guid}/shifts");
    public override async Task HandleAsync(ShiftsWrite r, CancellationToken ct) { var dto = await service.Shifts(Route<Guid>("Id"), r.Items, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public sealed class CalendarExceptionsEndpoint(ManufacturingCatalogService service) : Endpoint<ExceptionsWrite, CatalogView>
{
    public override void Configure() => Put("/api/v1/manufacturing-calendars/{Id:guid}/exceptions");
    public override async Task HandleAsync(ExceptionsWrite r, CancellationToken ct) { var dto = await service.Exceptions(Route<Guid>("Id"), r.Items, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
public sealed class CalendarAssignmentsEndpoint(ManufacturingCatalogService service) : Endpoint<AssignmentsWrite, CatalogView>
{
    public override void Configure() => Put("/api/v1/manufacturing-calendars/{Id:guid}/assignments");
    public override async Task HandleAsync(AssignmentsWrite r, CancellationToken ct) { var dto = await service.CalendarAssignments(Route<Guid>("Id"), r.Items, HttpContext, ct); Api.SetEtag(HttpContext, dto.Version); await Send.OkAsync(dto, ct); }
}
