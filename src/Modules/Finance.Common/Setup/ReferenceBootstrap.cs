using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Common.Setup;
public sealed class FinanceReferenceBootstrapReceipt:SetupEntity
{
    public string Resource {get;set;}="";
    public int PublishedCount {get;set;}
    public Guid CorrelationId {get;set;}
}
public sealed class ScopeBootstrapRequest
{
    public int Page {get;set;}=1;
    public int PageSize {get;set;}=25;
    public Guid? CorrelationId {get;set;}
}
public sealed record ScopeBootstrapResult(Guid AuditId,Guid CorrelationId,int PublishedCount,int Page,int PageSize,bool HasMore);
public sealed partial class ScopeCatalogService
{
    public Task<ScopeBootstrapResult> Bootstrap(string catalog,ScopeBootstrapRequest r,CancellationToken ct)
    {
        Api.RequirePermission(scope,"setup.bootstrap");Api.RequirePermission(scope,"scope."+catalog+".read");
        return store.WriteAsync(async token=>
        {
            var size=Api.PageSize(r.PageSize);var rows=await Query(catalog).OrderBy(x=>x.Id).Skip(Api.PageOffset(r.Page,size)).Take(size+1).ToListAsync(token);
            var audit=new FinanceReferenceBootstrapReceipt{Resource=catalog,CorrelationId=r.CorrelationId??Guid.CreateVersion7(),PublishedCount=Math.Min(size,rows.Count)};Api.NewEntity(audit,scope);store.Add(audit);
            foreach(var dto in rows.Take(size))
            {
                if(dto.Kind is "Company" or "Site")await store.PublishAsync(new ScopeReferenceChangedV1 {EventId=Guid.CreateVersion7(),CorrelationId=audit.CorrelationId,CausationId=audit.Id,TenantId=scope.TenantId,CompanyId=dto.CompanyId,Id=dto.Id,Version=dto.Version,Kind=dto.Kind,Code=dto.Code,Name=dto.Name,IsActive=dto.IsActive,IsDeleted=dto.IsDeleted,TimeZoneId=dto.TimeZoneId,CurrencyId=dto.Kind=="Company"?dto.DefaultCurrencyId:null},token);
                else await store.PublishAsync(new BootstrapReferenceChangedV1 {EventId=Guid.CreateVersion7(),CorrelationId=audit.CorrelationId,CausationId=audit.Id,TenantId=scope.TenantId,Id=dto.Id,Version=dto.Version,Kind=dto.Kind,Code=dto.Code,Name=dto.Name,IsActive=dto.IsActive,IsDeleted=dto.IsDeleted,TimeZoneId=dto.TimeZoneId,Locale=dto.Locale,Symbol=dto.Symbol,DecimalPlaces=dto.DecimalPlaces},token);
            }
            await store.SaveChangesAsync(token);return new ScopeBootstrapResult(audit.Id,audit.CorrelationId,audit.PublishedCount,Api.PageNumber(r.Page),size,rows.Count>size);
        },ct);
    }
}
public abstract class ScopeBootstrapEndpoint(ScopeCatalogService service):Endpoint<ScopeBootstrapRequest,ScopeBootstrapResult>
{
    protected abstract string Catalog {get;}
    public override void Configure(){Post("/api/v1/"+Catalog+"/reference-bootstrap");}
    public override async Task HandleAsync(ScopeBootstrapRequest r,CancellationToken ct)=>await Send.OkAsync(await service.Bootstrap(Catalog,r,ct),ct);
}
public sealed class TenantReferenceBootstrap(ScopeCatalogService s):ScopeBootstrapEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class CurrencyReferenceBootstrap(ScopeCatalogService s):ScopeBootstrapEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CompanyReferenceBootstrap(ScopeCatalogService s):ScopeBootstrapEndpoint(s){protected override string Catalog=>"companies";}
public sealed class SiteReferenceBootstrap(ScopeCatalogService s):ScopeBootstrapEndpoint(s){protected override string Catalog=>"sites";}
