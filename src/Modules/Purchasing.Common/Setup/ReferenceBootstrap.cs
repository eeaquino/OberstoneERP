using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
public sealed class SupplierBootstrapRequest {public int Page{get;set;}=1;public int PageSize{get;set;}=25;public Guid? CorrelationId{get;set;}}
public sealed record SupplierBootstrapResult(Guid AuditId,Guid CorrelationId,int PublishedCount,int Page,int PageSize,bool HasMore);
public sealed partial class SupplierCatalogService
{
 public Task<SupplierBootstrapResult> Bootstrap(string resource,SupplierBootstrapRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"setup.bootstrap");Api.RequirePermission(scope,"purchasing."+resource+".read");
  return store.WriteAsync(async token=>{
   var size=Api.PageSize(r.PageSize);var rows=await Query(resource).OrderBy(x=>x.Id).Skip(Api.PageOffset(r.Page,size)).Take(size+1).ToListAsync(token);
   var audit=new PurchasingBootstrapReceipt{Resource=resource,CorrelationId=r.CorrelationId??Guid.CreateVersion7(),PublishedCount=Math.Min(size,rows.Count)};Api.NewEntity(audit,scope);store.Add(audit);
   foreach(var row in rows.Take(size)){
    SetupEntity entity=resource=="suppliers"?await Suppliers.SingleAsync(x=>x.Id==row.Id,token):await Services.SingleAsync(x=>x.Id==row.Id,token);
    var snapshot=Snapshot(entity);await store.PublishAsync(snapshot switch{SupplierReferenceChangedV1 m=>m with{CorrelationId=audit.CorrelationId,CausationId=audit.Id},SupplierServiceReferenceChangedV1 m=>m with{CorrelationId=audit.CorrelationId,CausationId=audit.Id},_=>throw Missing()},token);
   }
   await store.SaveChangesAsync(token);return new SupplierBootstrapResult(audit.Id,audit.CorrelationId,audit.PublishedCount,Api.PageNumber(r.Page),size,rows.Count>size);
  },ct);
 }
}
public abstract class SupplierBootstrapEndpoint(SupplierCatalogService s):Endpoint<SupplierBootstrapRequest,SupplierBootstrapResult>
{protected abstract string Catalog{get;}public override void Configure()=>Post("/api/v1/"+Catalog+"/reference-bootstrap");public override async Task HandleAsync(SupplierBootstrapRequest r,CancellationToken ct)=>await Send.OkAsync(await s.Bootstrap(Catalog,r,ct),ct);}
public sealed class SupplierReferenceBootstrap(SupplierCatalogService s):SupplierBootstrapEndpoint(s){protected override string Catalog=>"suppliers";}
public sealed class SupplierServiceReferenceBootstrap(SupplierCatalogService s):SupplierBootstrapEndpoint(s){protected override string Catalog=>"supplier-services";}
