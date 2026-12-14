using FastEndpoints;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    public Task<RevisionDto> RevisionDelete(Guid partId,Guid id,ActionSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items.Revision.Delete");Text(body.Reason,"reason",500,true);var part=Part(partId);var r=Revision(partId,id);Api.RequireVersion(context,r.Version);if(r.Status!=RevisionStatus.Draft)throw new ApiException(409,"ImmutableRevision","Only drafts may be archived; released revisions require obsolete command.");r.IsDeleted=true;r.DeletedBy=scope.UserId;r.DeletedAt=DateTime.UtcNow;r.TransitionReason=body.Reason;Change(r);Change(part);await store.SaveChangesAsync(token);await RevisionPublish(r,part,token);await Publish(part,token);Api.SetEtag(context,r.Version);return RevisionDto(r);
    },ct);
}
public sealed class RevisionDeleteEndpoint(PartSetupService service):Endpoint<ActionSave,RevisionDto>{public override void Configure()=>Delete("/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}");public override async Task HandleAsync(ActionSave request,CancellationToken ct)=>await Send.OkAsync(await service.RevisionDelete(Route<Guid>("partId"),Route<Guid>("id"),request,HttpContext,ct),ct);}
