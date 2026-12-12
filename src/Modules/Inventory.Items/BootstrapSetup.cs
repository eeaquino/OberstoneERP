using FastEndpoints;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed record BootstrapRequest(string Kind,int Page=1,int PageSize=100);
public sealed record BootstrapResult(string Kind,int Page,int PageSize,int Published,bool HasMore);
public sealed partial class PartSetupService
{
    public Task<BootstrapResult> Bootstrap(BootstrapRequest request,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"setup.bootstrap");var size=Api.PageSize(request.PageSize);var page=Api.PageNumber(request.Page);var skip=Api.PageOffset(page,size);int count;bool more;
        switch(request.Kind)
        {
            case "Part":var parts=store.Query<Item>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId).OrderBy(x=>x.Id).Skip(skip).Take(size+1).ToList();count=Math.Min(parts.Count,size);more=parts.Count>size;foreach(var p in parts.Take(size))await Publish(p,token);break;
            case "Group":var groups=store.Query<ItemGroup>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId).OrderBy(x=>x.Id).Skip(skip).Take(size+1).ToList();count=Math.Min(groups.Count,size);more=groups.Count>size;foreach(var g in groups.Take(size))await store.PublishAsync(new ItemGroupChangedV1{TenantId=g.TenantId,CompanyId=g.CompanyId,Id=g.Id,Version=g.Version,Code=g.Code,Name=g.Name,ParentItemGroupId=g.ParentItemGroupId,IsActive=g.IsActive&&!g.IsDeleted},token);break;
            case "Family":var families=Families.OrderBy(x=>x.Id).Skip(skip).Take(size+1).ToList();count=Math.Min(families.Count,size);more=families.Count>size;foreach(var f in families.Take(size))await store.PublishAsync(new ProductFamilyChangedV1{TenantId=f.TenantId,CompanyId=f.CompanyId,Id=f.Id,Version=f.Version,Code=f.Code,Name=f.Name,IsActive=f.IsActive},token);break;
            case "Revision":var revisions=store.Query<ItemRevision>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId).OrderBy(x=>x.Id).Skip(skip).Take(size+1).ToList();count=Math.Min(revisions.Count,size);more=revisions.Count>size;foreach(var r in revisions.Take(size))await RevisionPublish(r,store.Query<Item>().Single(x=>x.Id==r.ItemId&&x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId),token);break;
            default:throw new ApiException(422,"InvalidKind","Choose Part, Group, Family, or Revision.","kind");
        }
        await store.SaveChangesAsync(token);return new BootstrapResult(request.Kind,page,size,count,more);
    },ct);
}
public sealed class ItemsBootstrapEndpoint(PartSetupService service):Endpoint<BootstrapRequest,BootstrapResult>
{
    public override void Configure()=>Post("/api/v1/inventory/parts/reference-bootstrap");
    public override async Task HandleAsync(BootstrapRequest request,CancellationToken ct)=>await Send.OkAsync(await service.Bootstrap(request,ct),ct);
}
