using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common.Setup;
public sealed class InventoryReferenceBootstrapReceipt:SetupEntity
{
    public string Resource {get;set;}="";
    public int PublishedCount {get;set;}
    public Guid CorrelationId {get;set;}
}
public sealed class InventoryBootstrapRequest
{
    public int Page {get;set;}=1;
    public int PageSize {get;set;}=25;
    public Guid? CorrelationId {get;set;}
}
public sealed record InventoryBootstrapResult(Guid AuditId,Guid CorrelationId,int PublishedCount,int Page,int PageSize,bool HasMore);
public sealed partial class InventoryCatalogService
{
    public Task<InventoryBootstrapResult> Bootstrap(string catalog,InventoryBootstrapRequest r,CancellationToken ct)
    {
        Api.RequirePermission(scope,"setup.bootstrap");Api.RequirePermission(scope,"inventory."+catalog+".read");
        return store.WriteAsync(async token=>
        {
            var size=Api.PageSize(r.PageSize);var rows=await Query(catalog).OrderBy(x=>x.Id).Skip(Api.PageOffset(r.Page,size)).Take(size+1).ToListAsync(token);
            var audit=new InventoryReferenceBootstrapReceipt{Resource=catalog,CorrelationId=r.CorrelationId??Guid.CreateVersion7(),PublishedCount=Math.Min(size,rows.Count)};Api.NewEntity(audit,scope);store.Add(audit);
            foreach(var dto in rows.Take(size))
            {
                BaseEntity entity=catalog switch {
                    "uoms"=>await Uoms.SingleAsync(x=>x.Id==dto.Id,token),
                    "uom-conversions"=>await Conversions.SingleAsync(x=>x.Id==dto.Id,token),
                    "warehouses"=>await Warehouses.SingleAsync(x=>x.Id==dto.Id,token),
                    "storage-locations"=>await Locations.SingleAsync(x=>x.Id==dto.Id,token),
                    "bins"=>await Bins.SingleAsync(x=>x.Id==dto.Id,token),
                    _=>throw Missing()};
                var snapshot=await Snapshot(entity,token);await store.PublishAsync(snapshot with {CorrelationId=audit.CorrelationId,CausationId=audit.Id},token);
            }
            await store.SaveChangesAsync(token);return new InventoryBootstrapResult(audit.Id,audit.CorrelationId,audit.PublishedCount,Api.PageNumber(r.Page),size,rows.Count>size);
        },ct);
    }
}
public abstract class InventoryBootstrapEndpoint(InventoryCatalogService service):Endpoint<InventoryBootstrapRequest,InventoryBootstrapResult>
{
    protected abstract string Catalog {get;}
    public override void Configure(){Post("/api/v1/"+Catalog+"/reference-bootstrap");}
    public override async Task HandleAsync(InventoryBootstrapRequest r,CancellationToken ct)=>await Send.OkAsync(await service.Bootstrap(Catalog,r,ct),ct);
}
public sealed class UomReferenceBootstrap(InventoryCatalogService s):InventoryBootstrapEndpoint(s){protected override string Catalog=>"uoms";}
public sealed class ConversionReferenceBootstrap(InventoryCatalogService s):InventoryBootstrapEndpoint(s){protected override string Catalog=>"uom-conversions";}
public sealed class WarehouseReferenceBootstrap(InventoryCatalogService s):InventoryBootstrapEndpoint(s){protected override string Catalog=>"warehouses";}
public sealed class LocationReferenceBootstrap(InventoryCatalogService s):InventoryBootstrapEndpoint(s){protected override string Catalog=>"storage-locations";}
public sealed class BinReferenceBootstrap(InventoryCatalogService s):InventoryBootstrapEndpoint(s){protected override string Catalog=>"bins";}
