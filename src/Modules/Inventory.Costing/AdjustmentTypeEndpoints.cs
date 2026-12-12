using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Costing;
public sealed class AdjustmentTypeRead(AdjustmentTypeService service):Endpoint<AdjustmentTypeSearch,object>
{
 public override void Configure()=>Get("/api/v1/cost-adjustment-types","/api/v1/cost-adjustment-types/{Id}","/api/v1/cost-adjustment-types/options","/api/v1/cost-adjustment-types/hydrate");
 public override async Task HandleAsync(AdjustmentTypeSearch request,CancellationToken ct)
 {
  if(request.Id!=Guid.Empty){await Send.OkAsync(service.Get(request.Id,HttpContext),ct);return;}
  if(HttpContext.Request.Path.Value!.EndsWith("/options",StringComparison.Ordinal))await Send.OkAsync(service.Options(request),ct);else await Send.OkAsync(service.List(request),ct);
 }
}
public sealed class AdjustmentTypeWrite(AdjustmentTypeService service):Endpoint<AdjustmentTypeWriteRequest,AdjustmentTypeDto>
{
 public override void Configure()=>Post("/api/v1/cost-adjustment-types");
 public override async Task HandleAsync(AdjustmentTypeWriteRequest request,CancellationToken ct)
 {
  var create=HttpContext.Request.Method=="POST";var dto=await service.Save(create?null:request.Id,request.Values,HttpContext,ct);if(create)HttpContext.Response.Headers.Location=$"/api/v1/cost-adjustment-types/{dto.Id}";await Send.ResponseAsync(dto,create?201:200,ct);
 }
}
public sealed class AdjustmentTypeUpdate(AdjustmentTypeService service):Endpoint<AdjustmentTypeWriteRequest,AdjustmentTypeDto>
{
 public override void Configure()=>Put("/api/v1/cost-adjustment-types/{Id}");
 public override async Task HandleAsync(AdjustmentTypeWriteRequest request,CancellationToken ct)=>await Send.OkAsync(await service.Save(request.Id,request.Values,HttpContext,ct),ct);
}
public sealed class AdjustmentTypeDelete(AdjustmentTypeService service):Endpoint<AdjustmentTypeArchiveRequest,AdjustmentTypeDto>
{
 public override void Configure()=>Delete("/api/v1/cost-adjustment-types/{Id}");
 public override async Task HandleAsync(AdjustmentTypeArchiveRequest request,CancellationToken ct)=>await Send.OkAsync(await service.Archive(request.Id,request.Reason,HttpContext,ct),ct);
}
public sealed class AdjustmentTypeArchive(AdjustmentTypeService service):Endpoint<AdjustmentTypeArchiveRequest,AdjustmentTypeDto>
{
 public override void Configure()=>Post("/api/v1/cost-adjustment-types/{Id}/archive");
 public override async Task HandleAsync(AdjustmentTypeArchiveRequest request,CancellationToken ct)=>await Send.OkAsync(await service.Archive(request.Id,request.Reason,HttpContext,ct),ct);
}
public sealed class AdjustmentTypeValidate(AdjustmentTypeService service):Endpoint<AdjustmentTypeSave,ValidationResult>
{
 public override void Configure()=>Post("/api/v1/cost-adjustment-types/validate");
 public override async Task HandleAsync(AdjustmentTypeSave request,CancellationToken ct)=>await Send.OkAsync(service.Validate(request),ct);
}
public sealed class AdjustmentTypeBootstrap(AdjustmentTypeService service):Endpoint<AdjustmentTypeBootstrapRequest,AdjustmentTypeBootstrapResult>
{
 public override void Configure()=>Post("/api/v1/cost-adjustment-types/publish-snapshots");
 public override async Task HandleAsync(AdjustmentTypeBootstrapRequest request,CancellationToken ct)=>await Send.OkAsync(await service.PublishSnapshots(request,ct),ct);
}
public sealed class AdjustmentTypeMetadata(IRequestScope scope):EndpointWithoutRequest<object>
{
 public override void Configure()=>Get("/api/v1/cost-adjustment-types/metadata");
 public override async Task HandleAsync(CancellationToken ct)
 {
  Api.RequirePermission(scope,"Inventory.Costing.AdjustmentTypes.Read");
  await Send.OkAsync(new{Directions=new[]{"Decrease","Increase"},Fields=new{Code=new{Required=true,MaxLength=50,Normalization="Trim uppercase",CompanyUnique=true,ArchivedCodeReserved=true},Name=new{Required=true,MaxLength=200},Description=new{MaxLength=500},SortOrder=new{Minimum=0},Flags=new[]{"RequiresApproval","RequiresReason","AllowPhysicalInventory","AllowCycleCount","AllowManualAdjustment","IsActive"}},States=new[]{"Active","Inactive","Archived"},Transitions=new[]{"Active:Edit","Inactive:Edit","Active:Archive","Inactive:Archive"},ArchiveReason=new{Required=true,MaxLength=500},Permissions=new[]{"Inventory.Costing.AdjustmentTypes.Read","Inventory.Costing.AdjustmentTypes.Create","Inventory.Costing.AdjustmentTypes.Edit","Inventory.Costing.AdjustmentTypes.Archive","Inventory.Costing.AdjustmentTypes.Bootstrap"},Concurrency="Strong If-Match required for edits/archive",Pagination=new{DefaultSize=25,MaximumSize=100,MaximumHydrationIds=100},Bootstrap=new{Url="/api/v1/cost-adjustment-types/publish-snapshots",Order="Code,Id",ArchivesIncluded=true,FreshEventId=true,PreserveSourceVersion=true,GlobalSnapshotIsolation=false,Rebuild="Controlled owner snapshots plus delta replay/new consumer dedup strategy"},Accounting=new{Owner="Finance.ItemAccounting",AccountOptionsUrl="/api/v1/finance/gl-accounts/options",WritableGLFields=false,LegacyDefaultOffsetAccountIgnored=true,OffsetPrecedence=new[]{"AuthorizedTransactionOverride","AdjustmentTypeMapping"},DirectionPolicy=new{Decrease="Offset debit / Inventory credit",Increase="Inventory debit / Offset credit"}},Features=new{ActualAdjustmentExecution=false,JournalPosting=false,StockMutation=false,RequiresReasonExecution=false,StoredPolicyOnly=true,ArchivedImmutable=true}},ct);
 }
}
