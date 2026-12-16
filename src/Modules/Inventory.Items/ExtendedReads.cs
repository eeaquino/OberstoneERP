using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed record AuditDto(Guid Id,long Version,DateTime CreatedAt,Guid CreatedBy,DateTime? ModifiedAt,Guid? ModifiedBy);
public sealed record RevisionHistoryDto(Guid Id,Guid RevisionId,string FromStatus,string ToStatus,string? Reason,Guid ActorId,DateTimeOffset At);
public sealed record RevisionDifferenceDto(string Field,string? Left,string? Right);
public sealed class DifferenceRequest { public Guid LeftId { get; set; } public Guid RightId { get; set; } }
public sealed partial class PartSetupService
{
    public AuditDto Audit(Guid id){Api.RequirePermission(scope,"Inventory.Items.Read");var p=Part(id);return new(p.Id,p.Version,p.CreatedAt,p.CreatedBy,p.ModifiedAt,p.ModifiedBy);}
    public PageResult<PolicyDto> HydrateWarehousePolicies(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return WarehousePolicyList(partId,body);}
    public PageResult<BarcodeDto> HydrateBarcodes(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return BarcodeList(partId,body);}
    public PageResult<AlternativeDto> HydrateAlternatives(Guid partId,ListRequest body){body.IncludeInactive=true;Error(body.Ids==null,"Required","ids","IDs required.");return AlternativeList(partId,body);}
    public PageResult<OptionDto> WarehousePolicyOptions(Guid partId,ListRequest body)
    {
        var page=WarehousePolicyList(partId,body);return new(page.Items.Select(x=>{var reference=References.SingleOrDefault(r=>r.Id==x.Stored.ReferenceId&&r.Kind=="Warehouse");return new OptionDto(x.Id,reference?.Code??x.Stored.ReferenceId.ToString(),reference?.Name??"Unresolved reference",x.Version,x.Stored.IsActive&&x.Validation.IsReady,x.Validation.IsReady?null:"ReferenceNotReady");}).ToList(),page.Page,page.PageSize,page.HasMore);
    }
    public PageResult<OptionDto> BarcodeOptions(Guid partId,ListRequest body){var page=BarcodeList(partId,body);return new(page.Items.Select(x=>new OptionDto(x.Id,x.Value.Barcode,x.Value.Description??x.Value.Barcode,x.Version,x.Value.IsActive,x.Value.IsActive?null:"Inactive")).ToList(),page.Page,page.PageSize,page.HasMore);}
    public PageResult<OptionDto> AlternativeOptions(Guid partId,ListRequest body){var page=AlternativeList(partId,body);return new(page.Items.Select(x=>{var p=Part(x.Value.AlternativeItemId);return new OptionDto(x.Id,p.ItemNumber,p.Name,x.Version,x.Value.IsActive&&p.SetupStatus==PartSetupStatus.Active,p.SetupStatus==PartSetupStatus.Active?null:"PartNotActive");}).ToList(),page.Page,page.PageSize,page.HasMore);}

}
public sealed class PartAuditEndpoint(PartSetupService service):Endpoint<ListRequest,AuditDto>{public override void Configure()=>Get("/api/v1/inventory/parts/{id:guid}/audit");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.Audit(Route<Guid>("id")),ct);}
public sealed class WarehousePolicyHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<PolicyDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/warehouses/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydrateWarehousePolicies(Route<Guid>("partId"),request),ct);}
public sealed class BarcodeHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<BarcodeDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/barcodes/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydrateBarcodes(Route<Guid>("partId"),request),ct);}
public sealed class AlternativeHydrateEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<AlternativeDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/alternatives/hydrate");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.HydrateAlternatives(Route<Guid>("partId"),request),ct);}
public sealed class WarehousePolicyOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/warehouses/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.WarehousePolicyOptions(Route<Guid>("partId"),request),ct);}
public sealed class BarcodeOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/barcodes/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.BarcodeOptions(Route<Guid>("partId"),request),ct);}
public sealed class AlternativeOptionsEndpoint(PartSetupService service):Endpoint<ListRequest,PageResult<OptionDto>>{public override void Configure()=>Get("/api/v1/inventory/parts/{partId:guid}/alternatives/options");public override Task HandleAsync(ListRequest request,CancellationToken ct)=>Send.OkAsync(service.AlternativeOptions(Route<Guid>("partId"),request),ct);}
