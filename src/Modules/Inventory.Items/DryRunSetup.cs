using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    public ValidationResult ValidateDraft(PartSave body,Guid? id=null)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read");var issues=new List<ValidationIssue>();Item draft;
        if(id.HasValue)
        {
            var existing=Part(id.Value);draft=new Item{Id=existing.Id,TenantId=existing.TenantId,CompanyId=existing.CompanyId,Version=existing.Version,ItemNumber=existing.ItemNumber,BaseUomId=existing.BaseUomId,SerialTracking=existing.SerialTracking,LotTracking=existing.LotTracking,RevisionControl=existing.RevisionControl,IsSetupManaged=existing.IsSetupManaged,HasBeenActivated=existing.HasBeenActivated,SetupStatus=existing.SetupStatus};
        }
        else draft=New(new Item{CompanyId=scope.CompanyId});
        Capture(issues, () => Rules.PartSaveRules.Apply(this, draft, body));
        if(issues.Count==0) { if(id.HasValue) { if(draft.Version==long.MaxValue)issues.Add(new("version","InvalidVersion","Record version cannot be advanced."));else draft.Version++; } issues.AddRange(Validate(draft).Issues); }
        return new(issues.Count==0,issues);
    }
}
public sealed class DraftPartValidateEndpoint(PartSetupService service):Endpoint<PartSave,ValidationResult>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/validate-draft");
    public override Task HandleAsync(PartSave request,CancellationToken ct)=>Send.OkAsync(service.ValidateDraft(request),ct);
}
public sealed class DraftPartUpdateValidateEndpoint(PartSetupService service):Endpoint<PartSave,ValidationResult>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/{id:guid}/validate-draft");
    public override Task HandleAsync(PartSave request,CancellationToken ct)=>Send.OkAsync(service.ValidateDraft(request,Route<Guid>("id")),ct);
}
