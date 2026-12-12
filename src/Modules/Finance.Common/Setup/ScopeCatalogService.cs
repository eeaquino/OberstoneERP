using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Common.Setup;

public sealed class ScopeQuery
{
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public bool IncludeInactive { get; set; }
    public Guid[] Ids { get; set; } = [];
    public Guid Id { get; set; }
}
public sealed class ScopeWrite
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Guid DefaultCurrencyId { get; set; }
    public string? Description { get; set; }
    public string? TimeZoneId { get; set; }
    public SiteType SiteType { get; set; }
    public string? Symbol {get;set;}
    public int DecimalPlaces {get;set;}=2;
    public string Locale {get;set;}="en-US";
}
public sealed record ScopeDto
{
    public Guid Id {get;init;}
    public string Code {get;init;}="";
    public string Name {get;init;}="";
    public Guid CompanyId {get;init;}
    public bool IsActive {get;init;}
    public bool IsDeleted {get;init;}
    public long Version {get;init;}
    public string? TimeZoneId {get;init;}
    public string Kind {get;init;}="";
    public Guid? DefaultCurrencyId {get;init;}
    public int? SiteType {get;init;}
    public string? Description {get;init;}
    public string? Locale {get;init;}
    public string? Symbol {get;init;}
    public int? DecimalPlaces {get;init;}
    public ScopeDto(){}
    public ScopeDto(Guid id,string code,string name,Guid companyId,bool isActive,bool isDeleted,long version,string? timeZoneId,string kind) {Id=id;Code=code;Name=name;CompanyId=companyId;IsActive=isActive;IsDeleted=isDeleted;Version=version;TimeZoneId=timeZoneId;Kind=kind;}
}
public sealed partial class ScopeCatalogService(IModuleStore<FinanceCommonModule> store, IRequestScope scope)
{
    public IQueryable<ScopeDto> Query(string kind)
    {
        if(kind=="tenants")return store.Query<Tenant>().Where(x=>x.Id==scope.TenantId).Select(x=>new ScopeDto {Id=x.Id,Code=x.Code,Name=x.Name,IsActive=x.IsActive,Version=x.Version,TimeZoneId=x.TimeZoneId,Locale=x.Locale,Kind="Tenant"});
        if(kind=="currencies")return store.Query<Currency>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId).Select(x=>new ScopeDto {Id=x.Id,Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,Symbol=x.Symbol,DecimalPlaces=x.DecimalPlaces,Kind="Currency"});
        if (kind == "companies")
            return store.Query<Company>().IgnoreQueryFilters().Where(x => x.TenantId == scope.TenantId && x.Id == scope.CompanyId)
                .Select(x => new ScopeDto {Id=x.Id,Code=x.Code,Name=x.Name,CompanyId=x.Id,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,DefaultCurrencyId=x.DefaultCurrencyId,Kind="Company"});
        return store.Query<Site>().IgnoreQueryFilters().Where(x => x.TenantId == scope.TenantId && x.CompanyId == scope.CompanyId)
            .Select(x => new ScopeDto {Id=x.Id,Code=x.Code,Name=x.Name,CompanyId=x.CompanyId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,Version=x.Version,TimeZoneId=x.TimeZoneId,SiteType=(int)x.SiteType,Description=x.Description,Kind="Site"});
    }
    public async Task<PageResult<ScopeDto>> List(string kind, ScopeQuery req, bool options, CancellationToken ct)
    {
        Api.RequirePermission(scope,"scope."+kind+".read");
        var q = Query(kind);
        if (options || !req.IncludeInactive) q = q.Where(x => x.IsActive && !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(req.Search)) { var search=req.Search.Trim(); q=q.Where(x=>x.Code.Contains(search)||x.Name.Contains(search)); }
        var size=Api.PageSize(req.PageSize);
        return Api.Page(await q.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(req.Page,size)).Take(size+1).ToListAsync(ct), req.Page,size);
    }
    public async Task<ScopeDto> Get(string kind, Guid id, CancellationToken ct)
    {
        Api.RequirePermission(scope,"scope."+kind+".read");
        return await Query(kind).SingleOrDefaultAsync(x=>x.Id==id,ct) ?? throw new ApiException(404,"NotFound","Record not found.");
    }
    public async Task<List<ScopeDto>> Hydrate(string kind, Guid[] ids, CancellationToken ct)
    {
        Api.RequirePermission(scope,"scope."+kind+".read");
        if(ids.Length>100) throw new ApiException(422,"BatchTooLarge","At most 100 IDs are allowed.","Ids");
        return await Query(kind).Where(x=>ids.Contains(x.Id)).OrderBy(x=>x.Code).ThenBy(x=>x.Id).ToListAsync(ct);
    }
    public Task<ScopeDto> Save(string kind, ScopeWrite req, bool create, bool archive, HttpContext context, CancellationToken ct)
    {
        Api.RequirePermission(scope,"scope."+kind+"."+(archive?"archive":create?"create":"update"));
        if(kind is "tenants" or "currencies")return SaveBootstrap(kind,req,create,archive,context,ct);
        return store.WriteAsync(async token=>
        {
            if(!await store.Query<Tenant>().AnyAsync(x=>x.Id==scope.TenantId&&x.IsActive,token))throw new ApiException(422,"TenantNotEligible","Create/activate the authenticated tenant before company/site setup.");
            BaseEntity entity;
            if(kind=="companies")
            {
                var q=store.Query<Company>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId && x.Id==scope.CompanyId);
                if(create) { if(await q.AnyAsync(token)) throw new ApiException(409,"CompanyAlreadyExists","Current authorized company already exists."); entity=new Company { Id=scope.CompanyId }; }
                else entity=await q.SingleOrDefaultAsync(x=>x.Id==req.Id,token) ?? throw new ApiException(404,"NotFound","Record not found.");
            }
            else
            {
                entity=create ? new Site { Id=Guid.CreateVersion7(),CompanyId=scope.CompanyId } : await store.Query<Site>().IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.Id==req.Id&&x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId,token) ?? throw new ApiException(404,"NotFound","Record not found.");
            }
            if(!create) { Api.RequireVersion(context,entity.Version); if(entity.IsDeleted&&!archive) throw new ApiException(409,"Archived","Archived records cannot be edited."); }
            if(!archive)
            {
                var code=Api.NormalizeCode(req.Code); var name=req.Name?.Trim()??"";
                if(name.Length is <1 or >200) throw new ApiException(422,"NameRequired","Name must contain 1 to 200 characters.","Name");
                if(kind=="companies")
                {
                    if(await store.Query<Company>().IgnoreQueryFilters().AnyAsync(x=>x.TenantId==scope.TenantId&&x.Code==code&&x.Id!=entity.Id,token)) throw new ApiException(409,"DuplicateCode","Company code is already reserved.","Code");
                    if(!await store.Query<Currency>().AnyAsync(x=>x.Id==req.DefaultCurrencyId&&x.TenantId==scope.TenantId&&x.IsActive&&!x.IsDeleted,token)) throw new ApiException(422,"CurrencyNotFound","A tenant currency is required.","DefaultCurrencyId");
                    var company=(Company)entity; company.Code=code;company.Name=name;company.IsActive=req.IsActive;company.DefaultCurrencyId=req.DefaultCurrencyId;
                }
                else
                {
                    if(await Query(kind).AnyAsync(x=>x.Code==code&&x.Id!=entity.Id,token)) throw new ApiException(409,"DuplicateCode","Site code is already reserved.","Code");
                    if(req.IsActive&&!await store.Query<Company>().AnyAsync(x=>x.Id==scope.CompanyId&&x.TenantId==scope.TenantId&&x.IsActive&&!x.IsDeleted,token)) throw new ApiException(422,"CompanyNotEligible","An active company is required.");
                    if(!Enum.IsDefined(req.SiteType)) throw new ApiException(422,"InvalidSiteType","Unknown site type.","SiteType");
                    if(string.IsNullOrWhiteSpace(req.TimeZoneId)) throw new ApiException(422,"TimeZoneRequired","A valid site time zone is required.","TimeZoneId");
                    try { TimeZoneInfo.FindSystemTimeZoneById(req.TimeZoneId); } catch(TimeZoneNotFoundException) { throw new ApiException(422,"InvalidTimeZone","Unknown time zone.","TimeZoneId"); }
                    if(req.Description?.Length>500) throw new ApiException(422,"DescriptionTooLong","Maximum description length is 500.","Description");
                    var site=(Site)entity;site.Code=code;site.Name=name;site.IsActive=req.IsActive;site.SiteType=req.SiteType;site.TimeZoneId=req.TimeZoneId;site.Description=req.Description;
                }
            }
            var now=DateTime.UtcNow;
            if(create) { entity.TenantId=scope.TenantId;entity.Version=1;entity.CreatedAt=now;entity.CreatedBy=scope.UserId; if(entity is Company c) store.Add(c);else store.Add((Site)entity); }
            else { entity.Version=checked(entity.Version+1);entity.ModifiedAt=now;entity.ModifiedBy=scope.UserId; }
            if(archive) {entity.IsDeleted=true;entity.DeletedAt=now;entity.DeletedBy=scope.UserId;if(entity is Company c)c.IsActive=false;else ((Site)entity).IsActive=false;}
            var dto=entity is Company companyDto ? new ScopeDto(entity.Id,companyDto.Code,companyDto.Name,entity.Id,companyDto.IsActive,entity.IsDeleted,entity.Version,null,"Company") {DefaultCurrencyId=companyDto.DefaultCurrencyId} : new ScopeDto(entity.Id,((Site)entity).Code,((Site)entity).Name,scope.CompanyId,((Site)entity).IsActive,entity.IsDeleted,entity.Version,((Site)entity).TimeZoneId,"Site") {SiteType=(int)((Site)entity).SiteType,Description=((Site)entity).Description};
            await store.PublishAsync(new ScopeReferenceChangedV1 {EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,CompanyId=dto.CompanyId,Id=dto.Id,Version=dto.Version,Kind=dto.Kind,Code=dto.Code,Name=dto.Name,IsActive=dto.IsActive,IsDeleted=dto.IsDeleted,TimeZoneId=dto.TimeZoneId,CurrencyId=dto.Kind=="Company"?dto.DefaultCurrencyId:null},token);
            await store.SaveChangesAsync(token);
            return dto;
        },ct);
    }
    public object Metadata(string kind)
    {
        Api.RequirePermission(scope,"scope."+kind+".read");
        if(kind is "tenants" or "currencies")return new {Resource=kind,Fields=new {Code=new {Required=true,MinLength=kind=="currencies"?3:1,MaxLength=kind=="currencies"?3:50},Name=new {Required=true,MinLength=1,MaxLength=kind=="currencies"?100:200},Symbol=new {Required=kind=="currencies",MinLength=1,MaxLength=10},DecimalPlaces=new {Min=0,Max=6},TimeZoneId=new {Default="UTC"},Locale=new {Default="en-US",MaxLength=20}},Scope="CurrentAuthenticatedTenantOnly",Actions=new[]{"create","update","archive"},Permissions=new[]{"read","create","update","archive"}.Select(x=>"scope."+kind+"."+x),LookupUrl="/api/v1/"+kind+"/options",BootstrapOrder=new[]{"tenants (Id from authenticated tenant)","currencies","companies (Id from authenticated company)","sites"}};
        return new { Resource=kind, Fields=new {Code=new {Required=true,MinLength=1,MaxLength=50,Normalization="TrimUpper"},Name=new {Required=true,MinLength=1,MaxLength=200},TimeZoneId=new {Required=kind=="sites"},DefaultCurrencyId=new {Required=kind=="companies"}}, SiteTypes=Enum.GetNames<SiteType>(), Actions=new[]{"create","update","archive"}, Permissions=new[]{"read","create","update","archive"}.Select(x=>"scope."+kind+"."+x), CompanySelection="CurrentAuthorizedCompanyOnly", Archive="Soft tombstone; ID/code remain reserved", LookupUrl="/api/v1/"+kind+"/options"};
    }
}
