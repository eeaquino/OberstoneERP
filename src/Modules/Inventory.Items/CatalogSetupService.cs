using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    private static CatalogDto GroupDto(ItemGroup g)=>new(g.Id,g.Version,g.Code,g.Name,g.Description,g.ParentItemGroupId,g.IsActive);
    private static CatalogDto FamilyDto(ProductFamily g)=>new(g.Id,g.Version,g.Code,g.Name,g.Description,null,g.IsActive);
    public PageResult<CatalogDto> CatalogList(bool groups,ListRequest request)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read"); var size=Api.PageSize(request.PageSize);var page=Math.Max(1,request.Page);var ids=request.Ids==null?null:ParseIds(request.Ids);
        var search=request.Search?.Trim().ToLowerInvariant();List<CatalogDto> rows;
        if(groups) { var query=Groups;if(!request.IncludeInactive)query=query.Where(x=>x.IsActive);if(search!=null)query=query.Where(x=>x.Code.ToLower().Contains(search)||x.Name.ToLower().Contains(search));if(ids!=null)query=query.Where(x=>ids.Contains(x.Id));rows=query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList().Select(GroupDto).ToList(); }
        else { var query=Families;if(!request.IncludeInactive)query=query.Where(x=>x.IsActive);if(search!=null)query=query.Where(x=>x.Code.ToLower().Contains(search)||x.Name.ToLower().Contains(search));if(ids!=null)query=query.Where(x=>ids.Contains(x.Id));rows=query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList().Select(FamilyDto).ToList(); }
        return new(rows.Take(size).ToList(),page,size,rows.Count>size);
    }
    public CatalogDto CatalogGet(bool groups,Guid id,HttpContext context){Api.RequirePermission(scope,"Inventory.Items.Read");var dto=groups?GroupDto(Groups.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"GroupNotFound","Group not found.")):FamilyDto(Families.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"FamilyNotFound","Family not found."));Api.SetEtag(context,dto.Version);return dto;}
    public Task<CatalogDto> CatalogSave(bool groups,Guid? id,CatalogSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,groups?(id.HasValue?"Inventory.Items.Groups.Edit":"Inventory.Items.Groups.Create"):(id.HasValue?"Inventory.Items.Families.Edit":"Inventory.Items.Families.Create"));GuardActivationSelection();var code=Code(body.Code,"code");var name=Text(body.Name,"name",200,true);var description=Text(body.Description,"description",500);CatalogDto dto;
        if(groups)
        {
            var g=id.HasValue?Groups.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"GroupNotFound","Group not found."):New(new ItemGroup{CompanyId=scope.CompanyId});if(id.HasValue)Api.RequireVersion(context,g.Version);Error(store.Query<ItemGroup>().Any(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.Id!=g.Id&&x.Code.ToUpper()==code),"DuplicateGroupCode","code","Group code reserved.");
            var seen=new HashSet<Guid>{g.Id};var parent=body.ParentId;while(parent.HasValue){Error(seen.Count>=256,"HierarchyTooDeep","parentId","Hierarchy depth is limited to 255 levels.");Error(!seen.Add(parent.Value),"GroupCycle","parentId","Group hierarchy must be acyclic.");var p=Groups.SingleOrDefault(x=>x.Id==parent)??throw new ApiException(422,"ReferenceNotReady","Parent group missing in this scope.","parentId");Error(!p.IsActive,"InactiveReference","parentId","Parent is inactive.");parent=p.ParentItemGroupId;}
            g.Code=code;g.Name=name;g.Description=description;g.ParentItemGroupId=body.ParentId;g.Level=seen.Count-1;g.HierarchyPath=null;g.IsActive=body.IsActive;if(id.HasValue)Change(g);else store.Add(g);await store.SaveChangesAsync(token);await store.PublishAsync(new ItemGroupChangedV1{TenantId=g.TenantId,CompanyId=g.CompanyId,Id=g.Id,Version=g.Version,Code=g.Code,Name=g.Name,ParentItemGroupId=g.ParentItemGroupId,IsActive=g.IsActive},token);dto=GroupDto(g);
        }
        else
        {
            Error(body.ParentId.HasValue,"NotSupported","parentId","Families are not hierarchical.");var f=id.HasValue?Families.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"FamilyNotFound","Family not found."):new ProductFamily();if(id.HasValue)Api.RequireVersion(context,f.Version);Error(Families.Any(x=>x.Id!=f.Id&&x.Code.ToUpper()==code),"DuplicateFamilyCode","code","Family code reserved.");f.Code=code;f.Name=name;f.Description=description;f.IsActive=body.IsActive;if(id.HasValue)Api.Changed(f,scope);else{Api.NewEntity(f,scope);store.Add(f);}await store.SaveChangesAsync(token);await store.PublishAsync(new ProductFamilyChangedV1{TenantId=f.TenantId,CompanyId=f.CompanyId,Id=f.Id,Version=f.Version,Code=f.Code,Name=f.Name,IsActive=f.IsActive},token);dto=FamilyDto(f);
        }
        Api.SetEtag(context,dto.Version);return dto;
    },ct);
}
