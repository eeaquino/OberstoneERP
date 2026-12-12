using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing;
public sealed class CostingReferenceWriter(IModuleStore<InventoryCostingModule> store, IProjectionExecutionContext? execution = null)
{
 internal Task Apply<T>(IIntegrationEvent actualMessage,Guid eventId,Guid tenant,Guid company,Guid id,long version,string handler,Action<T> update,Guid? partId,CancellationToken ct) where T:ProjectionEntity,new()
 {
  var current=execution?.Current;
  if(current?.ReadOnly==true)throw new InvalidOperationException("Incoming costing projections cannot write in a read-only export scope.");
  if(current!=null&&(current.Owner!="Inventory.Costing"||current.TenantId!=tenant||(!current.AllCompanies&&current.CompanyId!=company)))throw new InvalidOperationException("Projection execution scope mismatch.");
  if(actualMessage.EventId!=eventId)throw new InvalidOperationException("Projection must receive the actual incoming event.");
  var sealedCorrection=ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Inventory.Costing",actualMessage);
  if(current?.IsStandby==true&&current.Import!=null&&!sealedCorrection)throw new InvalidOperationException("Frozen projection provenance does not bind this actual incoming event.");
  return store.WriteAsync(async token=>
 {
  if(eventId==Guid.Empty||tenant==Guid.Empty||id==Guid.Empty||version<=0)throw new InvalidOperationException("Invalid reference envelope.");
  if(store.Query<CostingReceipt>().Any(x=>x.TenantId==tenant&&x.CompanyId==company&&x.EventId==eventId&&x.Handler==handler))return false;
  var row=store.Query<T>().SingleOrDefault(x=>x.TenantId==tenant&&x.CompanyId==company&&x.Id==id);
  if(row!=null&&(row.TenantId!=tenant||row.CompanyId!=company))throw new InvalidOperationException("Reference scope mismatch.");
  var observedVersion=row?.Version??0;
  if(row is ReleasedCostInput released)
  {
   if(handler==nameof(CostingMethodReleasedHandler))observedVersion=released.ReleaseVersion>0?released.ReleaseVersion:(!string.IsNullOrEmpty(released.SnapshotJson)?released.Version:0);
   else if(handler==nameof(CostingMethodObsoletedHandler))observedVersion=Math.Max(released.ReleaseVersion,released.EligibilityVersion);
  }
  // Independent frozen facets never relax the ordinary live aggregate version guard.
  if(current?.IsStandby!=true)observedVersion=Math.Max(observedVersion,row?.Version??0);
  if(row==null||version>observedVersion||version==observedVersion&&sealedCorrection)
  {
   if(sealedCorrection)CostingFrozenReleaseGuard.Validate(actualMessage);
   if(row==null){row=new T{Id=id,TenantId=tenant,CompanyId=company,CreatedAt=DateTimeOffset.UtcNow};store.Add(row);}update(row);row.Version=Math.Max(row.Version,version);row.ModifiedAt=DateTimeOffset.UtcNow;
   var sourceTimestamp=actualMessage.Timestamp.ToUniversalTime();
   switch(row)
   {
    case CostingPartReference p:p.SourceTimestamp=sourceTimestamp;if(sealedCorrection)p.CostingIdentityVersion=version;break;
    case CostingCatalogReference catalog:catalog.SourceTimestamp=sourceTimestamp;break;
    case CostingRateReference rate:rate.SourceTimestamp=sourceTimestamp;break;
    case ReleasedCostInput input:
     if(actualMessage is ManufacturingMethodObsoletedV1){input.EligibilityTimestamp=sourceTimestamp;}
     else {input.ReleaseVersion=version;input.ReleaseTimestamp=sourceTimestamp;}
     input.SourceTimestamp=input.EligibilityVersion>0&&input.EligibilityVersion>=input.ReleaseVersion?input.EligibilityTimestamp:input.ReleaseTimestamp;
     break;
   }
   // Standby replay only writes foreign projections and their generation-scoped receipt.
   // Current=null is ordinary live execution; the root store resolves its live tenant pointer.
   if(current?.IsStandby!=true)
   {
   var policies=store.Query<PartCostingPolicy>().Where(x=>x.TenantId==tenant&&(company==Guid.Empty||x.CompanyId==company)&&(!partId.HasValue||x.PartId==partId)).ToList();
   foreach(var p in policies){PartCostingPolicy? effective=p;if(p.Mode=="Inherit"){effective=null;foreach(var level in new[]{(p.SiteId,(Guid?)null),((Guid?)null,(Guid?)null)}.Distinct()){var matches=store.Query<PartCostingPolicy>().Where(x=>x.TenantId==p.TenantId&&x.CompanyId==p.CompanyId&&x.PartId==p.PartId&&x.Id!=p.Id&&x.SiteId==level.Item1&&x.WarehouseId==level.Item2&&x.Mode=="Override"&&x.IsActive&&x.Status=="Approved"&&x.EffectiveFrom<=p.EffectiveFrom&&(x.EffectiveTo==null||p.EffectiveFrom<x.EffectiveTo)).Take(2).ToList();if(matches.Count>1)break;if(matches.Count==1){effective=matches[0];break;}}}var method=effective?.CostingMethod??p.CostingMethod;var currency=effective?.CurrencyId??p.CurrencyId;p.ReadinessVersion++;await store.PublishAsync(new CostingPolicyChangedV1{TenantId=p.TenantId,CompanyId=p.CompanyId,Id=p.Id,Version=p.ReadinessVersion,PartId=p.PartId,PartSourceVersion=store.Query<CostingPartReference>().SingleOrDefault(x=>x.Id==p.PartId&&x.TenantId==tenant&&x.CompanyId==p.CompanyId)?.Version??p.PartSourceVersion,PolicyId=p.Id,PolicyVersion=p.Version,CostingMethod=method,CurrencyId=currency,SiteId=p.SiteId,WarehouseId=p.WarehouseId,EffectiveFrom=p.EffectiveFrom,EffectiveTo=p.EffectiveTo,IsActive=p.IsActive&&p.Status=="Approved"&&effective!=null,Status=p.Status,CausationId=eventId},token);await store.PublishAsync(new CostReadinessChangedV1{TenantId=p.TenantId,CompanyId=p.CompanyId,Id=p.Id,Version=p.ReadinessVersion,PartId=p.PartId,PartSourceVersion=store.Query<CostingPartReference>().SingleOrDefault(x=>x.Id==p.PartId&&x.TenantId==tenant&&x.CompanyId==p.CompanyId)?.Version??p.PartSourceVersion,PolicyId=p.Id,PolicyVersion=p.Version,CostingMethod=method,CurrencyId=currency,SiteId=p.SiteId,WarehouseId=p.WarehouseId,EffectiveFrom=p.EffectiveFrom,EffectiveTo=p.EffectiveTo,IsActive=p.IsActive&&p.Status=="Approved"&&effective!=null,IsReady=false,Issues=["ReferenceChangedRevalidationRequired"],CausationId=eventId},token);}
  }
  }
  store.Add(new CostingReceipt{Id=Guid.CreateVersion7(),TenantId=tenant,CompanyId=company,EventId=eventId,Handler=handler,CreatedAt=DateTimeOffset.UtcNow});await store.SaveChangesAsync(token);return true;
 },ct);
 }
}
public sealed class CostingPartHandler(CostingReferenceWriter writer):IIntegrationEventHandler<PartChangedV1>
{
 public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)=>writer.Apply<CostingPartReference>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingPartHandler),x=>{if(x.BaseUomId!=m.BaseUomId||x.ItemType!=m.ItemType||x.ProductType!=m.ProductType||x.SerialTracking!=m.SerialTracking||x.LotTracking!=m.LotTracking||x.RevisionControl!=m.RevisionControl)x.CostingIdentityVersion=m.Version;x.ProductType=m.ProductType;x.SerialTracking=m.SerialTracking;x.LotTracking=m.LotTracking;x.RevisionControl=m.RevisionControl;x.Number=m.PartNumber;x.Name=m.Name;x.ItemType=m.ItemType;x.SetupStatus=m.SetupStatus;x.LifecycleStatus=m.LifecycleStatus;x.BaseUomId=m.BaseUomId;x.IsActive=m.SetupStatus!="Archived";x.ObservedAt=DateTimeOffset.UtcNow;},m.Id,ct);
}
public sealed class CostingScopeHandler(CostingReferenceWriter writer):IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind=="Company"&&m.Id!=m.CompanyId || m.CompanyId==Guid.Empty)throw new InvalidOperationException("Invalid company/site scope snapshot.");
  return m.Kind is not ("Company" or "Site")?Task.CompletedTask:writer.Apply<CostingCatalogReference>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingScopeHandler),x=>{x.Kind=m.Kind;x.ParentId=m.Kind=="Site"?m.CompanyId:null;x.CurrencyId=m.Kind=="Company"?m.CurrencyId:null;x.IsActive=m.IsActive&&!m.IsDeleted;x.ObservedAt=DateTimeOffset.UtcNow;},null,ct);
 }
}
public sealed class CostingBootstrapHandler(CostingReferenceWriter writer):IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
 public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Currency"?Task.CompletedTask:writer.Apply<CostingCatalogReference>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingBootstrapHandler),x=>{x.Kind="Currency";x.IsActive=m.IsActive&&!m.IsDeleted;x.ObservedAt=DateTimeOffset.UtcNow;},null,ct);
}
public sealed class CostingInventoryReferenceHandler(CostingReferenceWriter writer):IIntegrationEventHandler<InventoryReferenceChangedV1>
{
 public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind is not ("Uom" or "Warehouse")?Task.CompletedTask:writer.Apply<CostingCatalogReference>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingInventoryReferenceHandler),x=>{x.Kind=m.Kind;x.ParentId=m.SiteId;x.IsActive=m.IsActive&&!m.IsDeleted;x.ObservedAt=DateTimeOffset.UtcNow;},null,ct);
}
public sealed class CostingBomReleasedHandler(CostingReferenceWriter writer):IIntegrationEventHandler<BomVersionReleasedV1>
{
 public Task HandleAsync(BomVersionReleasedV1 m,CancellationToken ct=default)=>writer.Apply<ReleasedCostInput>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingBomReleasedHandler),x=>{x.Kind="Bom";x.PartId=m.PartId;x.SiteId=m.SiteId;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.SnapshotJson=m.SnapshotJson;x.IsActive=true;x.ObservedAt=DateTimeOffset.UtcNow;},m.PartId,ct);
}
public sealed class CostingRoutingReleasedHandler(CostingReferenceWriter writer):IIntegrationEventHandler<RoutingVersionReleasedV1>
{
 public Task HandleAsync(RoutingVersionReleasedV1 m,CancellationToken ct=default)=>writer.Apply<ReleasedCostInput>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingRoutingReleasedHandler),x=>{x.Kind="Routing";x.PartId=m.PartId;x.SiteId=m.SiteId;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.SnapshotJson=m.SnapshotJson;x.IsActive=true;x.ObservedAt=DateTimeOffset.UtcNow;},m.PartId,ct);
}
public sealed class CostingMethodReleasedHandler(CostingReferenceWriter writer):IIntegrationEventHandler<ManufacturingMethodReleasedV1>
{
 public Task HandleAsync(ManufacturingMethodReleasedV1 m,CancellationToken ct=default)=>writer.Apply<ReleasedCostInput>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingMethodReleasedHandler),x=>{x.ReleaseVersion=m.Version;x.Kind="Method";x.PartId=m.PartId;x.SiteId=m.SiteId;x.PartSourceVersion=m.PartSourceVersion;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.SnapshotJson=m.BomSnapshotJson;x.RoutingSnapshotJson=m.RoutingSnapshotJson;x.BomVersionId=m.BomVersionId;x.BomSourceVersion=m.BomSourceVersion;x.RoutingVersionId=m.RoutingVersionId;x.RoutingSourceVersion=m.RoutingSourceVersion;x.OutputUomId=m.OutputUomId;x.OutputBaseQuantity=m.OutputBaseQuantity;x.OutputToPartBaseFactor=m.OutputToPartBaseFactor;x.MinimumQuantity=m.MinimumQuantity;x.MaximumQuantity=m.MaximumQuantity;var outputEvidence=m.Evidence.Where(e=>e.Kind=="Uom"&&e.Id==m.OutputUomId).Take(10001).ToArray();var validOutputEvidence=outputEvidence.Length is >0 and <=10000&&outputEvidence.All(e=>e.ExpectedVersion>0&&e.ObservedVersion>=e.ExpectedVersion)&&outputEvidence.Select(e=>e.ObservedVersion).Distinct().Take(2).Count()==1;x.OutputUomSourceVersion=validOutputEvidence?outputEvidence[0].ObservedVersion:0;x.OutputUomRequiredVersion=validOutputEvidence?outputEvidence.Max(e=>e.ExpectedVersion):0;x.IsActive=m.Version>x.EligibilityVersion;x.ObservedAt=DateTimeOffset.UtcNow;},m.PartId,ct);
}
public sealed class CostingRateHandler(CostingReferenceWriter writer):IIntegrationEventHandler<ManufacturingCostRateChangedV1>
{
 public Task HandleAsync(ManufacturingCostRateChangedV1 m,CancellationToken ct=default)
 {
  if(m.CompanyId==Guid.Empty||m.TargetId==Guid.Empty||m.CurrencyId==Guid.Empty||m.TargetKind is not ("WorkCenter" or "ResourceGroup" or "Resource")||m.RateKind is not ("Labor" or "Machine" or "Overhead")||m.Status is not ("Draft" or "Approved" or "Archived")||m.AmountPerHour<0||m.AmountPerHour>999999999999999m||decimal.Round(m.AmountPerHour,4)!=m.AmountPerHour||m.EffectiveTo<=m.EffectiveFrom)throw new InvalidOperationException("Invalid explicit manufacturing cost rate snapshot.");
  return writer.Apply<CostingRateReference>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingRateHandler),x=>{x.Kind="ManufacturingCostRate";x.TargetKind=m.TargetKind;x.TargetId=m.TargetId;x.RateKind=m.RateKind;x.CurrencyId=m.CurrencyId;x.AmountPerHour=m.AmountPerHour;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.Status=m.Status;x.IsActive=m.IsActive&&m.Status!="Archived";x.ObservedAt=DateTimeOffset.UtcNow;},null,ct);
 }
}
public sealed class CostingMethodObsoletedHandler(CostingReferenceWriter writer):IIntegrationEventHandler<ManufacturingMethodObsoletedV1>
{
 public Task HandleAsync(ManufacturingMethodObsoletedV1 m,CancellationToken ct=default)=>writer.Apply<ReleasedCostInput>(m,m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingMethodObsoletedHandler),x=>{x.EligibilityVersion=m.Version;x.IsActive=false;x.Kind="Method";x.PartId=m.PartId;x.ObservedAt=DateTimeOffset.UtcNow;},m.PartId,ct);
}
