using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;
public sealed class BomReference : ProjectionEntity
{
 public string Kind { get; set; } = "";
 public string Code { get; set; } = "";
 public string Name { get; set; } = "";
 public long SourceVersion { get; set; }
 public DateTimeOffset ObservedAt { get; set; }
 public Guid? PartId { get; set; }
 public long PartVersion { get; set; }
 public Guid? BaseUomId { get; set; }
 public Guid? TargetUomId { get; set; }
 public decimal? Factor { get; set; }
 public int? UomClass { get; set; }
 public int? DecimalPlaces { get; set; }
 public string Status { get; set; } = "";
 public string RevisionControl { get; set; } = "";
 public string ItemType { get; set; } = "";
 public string SerialTracking { get; set; } = "None";
 public DateOnly? EffectiveFrom { get; set; }
 public DateOnly? EffectiveTo { get; set; }
 public bool IsDefault { get; set; }
}
public sealed class BomPartReferenceHandler(IModuleStore<BillOfMaterialsModule> store,IProjectionExecutionContext? projectionContext=null) : IIntegrationEventHandler<PartChangedV1>
{
 public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)=>BomReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Part",r=>{r.Code=m.PartNumber;r.Name=m.Name;r.IsActive=m.IsActive && m.LifecycleStatus is not ("Discontinued" or "OnHold");r.BaseUomId=m.BaseUomId;r.RevisionControl=m.RevisionControl;r.ItemType=m.ItemType;r.SerialTracking=m.SerialTracking;r.Status=m.SetupStatus;},ct,projectionContext,m);
}
public sealed class BomRevisionReferenceHandler(IModuleStore<BillOfMaterialsModule> store,IProjectionExecutionContext? projectionContext=null) : IIntegrationEventHandler<RevisionReferenceChangedV1>
{
 public Task HandleAsync(RevisionReferenceChangedV1 m,CancellationToken ct=default)=>BomReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Revision",r=>{r.Code=m.RevisionCode;r.IsActive=m.IsActive;r.PartId=m.PartId;r.PartVersion=m.PartVersion;r.Status=m.Status;r.EffectiveFrom=m.EffectiveFrom;r.EffectiveTo=m.EffectiveTo;r.IsDefault=m.IsDefault;},ct,projectionContext,m);
}
public sealed class BomInventoryReferenceHandler(IModuleStore<BillOfMaterialsModule> store,IProjectionExecutionContext? projectionContext=null) : IIntegrationEventHandler<InventoryReferenceChangedV1>
{
 public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind is not ("Uom" or "Conversion"))return Task.CompletedTask;
  return BomReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,r=>{r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive&&!m.IsDeleted;r.BaseUomId=m.BaseUomId;r.TargetUomId=m.TargetUomId;r.PartId=m.ItemId;r.Factor=m.ConversionFactor;r.UomClass=m.UomClass;r.DecimalPlaces=m.DecimalPlaces;},ct,projectionContext,m);
 }
}
public sealed class BomScopeReferenceHandler(IModuleStore<BillOfMaterialsModule> store,IProjectionExecutionContext? projectionContext=null) : IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)=>BomReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,r=>{r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive&&!m.IsDeleted;},ct,projectionContext,m);
}
internal static class BomReferenceWriter
{
 internal static Task Upsert(IModuleStore<BillOfMaterialsModule> store,Guid tenant,Guid company,Guid id,long version,DateTimeOffset observed,string kind,Action<BomReference> apply,CancellationToken ct,IProjectionExecutionContext? projectionContext=null,IIntegrationEvent? actualMessage=null)
 {
  if(tenant==Guid.Empty||id==Guid.Empty||version<=0||company==Guid.Empty&&kind is not ("Uom" or "Conversion"))throw new ArgumentException("Invalid reference scope.");
  var generation=BomProjectionScope.Generation(projectionContext,tenant,company,writing:true);
   return store.WriteAsync(async token=>{
   var row=store.Query<BomReference>().SingleOrDefault(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id);
   if(row!=null&&(row.TenantId!=tenant||row.CompanyId!=company||row.Kind!=kind))throw new InvalidOperationException("Reference scope/identity mismatch.");
   var allowEqual=actualMessage is not null&&ProjectionSourceGuards.AllowEqualVersionCorrection(projectionContext,"Manufacturing.BillOfMaterials",actualMessage);
   if(row!=null&&(row.SourceVersion>version||row.SourceVersion==version&&!allowEqual))return false;
   if(row==null){row=new(){Id=id,GenerationId=generation,TenantId=tenant,CompanyId=company,Kind=kind,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}else row.Version++;
   apply(row);row.SourceVersion=version;row.ObservedAt=observed;row.ModifiedAt=DateTimeOffset.UtcNow;
   await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
