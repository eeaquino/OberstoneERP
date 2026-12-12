using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Entities;

namespace OberstoneERP.Modules.Inventory.Costing;

public sealed partial class CostingService
{
 readonly Guid? readTenantId;
 readonly Guid? readCompanyId;
 Guid ReadTenantId=>readTenantId??scope.TenantId;
 Guid ReadCompanyId=>readCompanyId??scope.CompanyId;

 // An internal read boundary, not an invented request identity or permission grant.
 // The exporter validates the infrastructure-installed scope before constructing this reader.
 internal CostingService(IModuleStore<InventoryCostingModule> store,Guid tenantId,Guid companyId):this(store,null!)
 {
  if(tenantId==Guid.Empty||companyId==Guid.Empty)throw new InvalidOperationException("A concrete trusted read scope is required.");
  readTenantId=tenantId;readCompanyId=companyId;
 }

 internal PartCostingPolicy? ResolveOwnedMaster(PartCostingPolicy p)
 {
  if(p.Mode=="Override")return p;
  foreach(var level in new[]{(p.SiteId,(Guid?)null),((Guid?)null,(Guid?)null)}.Distinct())
  {
   var matches=Policies.Where(x=>x.Id!=p.Id&&x.PartId==p.PartId&&x.SiteId==level.Item1&&x.WarehouseId==level.Item2&&x.Mode=="Override"&&x.IsActive&&x.Status=="Approved"&&x.EffectiveFrom<=p.EffectiveFrom&&(x.EffectiveTo==null||p.EffectiveFrom<x.EffectiveTo)).Take(2).ToList();
   if(matches.Count>1)throw new InvalidOperationException("Ambiguous authoritative costing inheritance.");
   if(matches.Count==1)return matches[0];
  }
  return null;
 }

 // No business mutation, outbox, cached readiness, estimates, rates, FX, stock or approval writes.
 // Foreign queries flow through the root store's fixed NEW-generation filter.
 internal CostReadinessChangedV1 ComputeFrozenReadiness(PartCostingPolicy p,DateTimeOffset timestamp)
 {
  if(p.TenantId!=ReadTenantId||p.CompanyId!=ReadCompanyId)throw new InvalidOperationException("Costing read scope mismatch.");
  var issues=Validate(p).Issues.ToList();
  var effective=p.Mode=="Inherit"?ResolveCore(new(p.PartId,p.SiteId,p.WarehouseId,p.EffectiveFrom),p.Id).Policy:null;
  var effectiveId=effective?.Id??p.Id;var effectiveVersion=effective?.Version??p.Version;
  var method=effective?.Values.CostingMethod??p.CostingMethod;var currency=effective?.Values.CurrencyId??p.CurrencyId;
  var date=p.EffectiveFrom.ToDateTime(TimeOnly.MinValue);
  var matches=Costs.Where(x=>x.PolicyId==effectiveId&&x.PolicyVersion==effectiveVersion&&x.Status==CostVersionStatus.Approved&&x.VersionType==CostVersionType.Current&&x.EffectiveDate<=date&&(x.ExpirationDate==null||date<x.ExpirationDate)).OrderBy(x=>x.EffectiveDate).ThenBy(x=>x.Id).Take(2).ToList();
  var cost=matches.Count==1?matches[0]:null;
  if(matches.Count>1)issues.Add(new("standardCost","AmbiguousCostVersion","Multiple applicable approved current costs."));
  if(p.Status!="Approved"||!p.IsActive)issues.Add(new("policy","PolicyNotApproved","Policy is not approved."));
  if(method=="StandardCosting")
  {
   if(cost==null)issues.Add(new("standardCost","ReferenceNotReady","Applicable approved current standard cost required."));
   else
   {
    issues.AddRange(Validate(cost).Issues);
    var values=new[]{cost.MaterialCost,cost.LaborCost,cost.OverheadCost,cost.SubcontractCost,cost.FreightCost,cost.OtherCost};
    if(cost.Version<=0||!cost.IsActive||cost.IsDeleted||!cost.ApprovedBy.HasValue||cost.ApprovedBy==Guid.Empty)issues.Add(new("standardCost","ReferenceNotReady","Positive approved immutable cost evidence required."));
    if(cost.CreatedBy==Guid.Empty||cost.CreatedAt==default||cost.CreatedAt.Kind==DateTimeKind.Local||cost.ApprovedAt==null||cost.ApprovedAt==default(DateTime)||cost.ApprovedAt.Value.Kind==DateTimeKind.Local||values.Any(x=>x<0||x>999999999999999m||decimal.Round(x,4)!=x))issues.Add(new("standardCost","InvalidCost","Frozen approved cost audit and economics are invalid."));
    try{if(values.Sum()!=cost.TotalCost)issues.Add(new("standardCost","InvalidCost","Frozen approved economic buckets do not equal total."));}catch(OverflowException){issues.Add(new("standardCost","InvalidCost","Frozen approved total overflows."));}
   }
  }
  var part=Parts.SingleOrDefault(x=>x.Id==p.PartId);
  var company=Refs.SingleOrDefault(x=>x.Id==ReadCompanyId&&x.CompanyId==ReadCompanyId&&x.Kind=="Company");
  if(company==null||company.Version<=0||company.CurrencyId is null||company.CurrencyId==Guid.Empty||company.CurrencyId!=currency)issues.Add(new("currencyId","CurrencyMismatch","Exact observed company functional currency is required; FX is not inferred."));
  var currencyRef=Refs.SingleOrDefault(x=>x.Id==currency&&x.Kind=="Currency");
  var outputRef=part==null?null:Refs.SingleOrDefault(x=>x.Id==part.BaseUomId&&x.Kind=="Uom");
  if(part==null||part.Version<=0||currencyRef==null||currencyRef.Version<=0||outputRef==null||outputRef.Version<=0)issues.Add(new("references","ReferenceNotReady","Positive observed NEW-generation part/currency/output-UOM source versions are required."));
  if(part is {IsActive:false})issues.Add(new("partId","InactiveReference","Part is inactive."));
  var coverageTo=p.EffectiveTo;if(cost?.ExpirationDate is {} end&&(!coverageTo.HasValue||DateOnly.FromDateTime(end)<coverageTo.Value))coverageTo=DateOnly.FromDateTime(end);
  return new CostReadinessChangedV1{EventId=Guid.Empty,Timestamp=timestamp,TenantId=p.TenantId,CompanyId=p.CompanyId,Id=p.Id,Version=p.ReadinessVersion,PartId=p.PartId,PartSourceVersion=part?.Version??p.PartSourceVersion,PolicyId=p.Id,PolicyVersion=p.Version,CostingMethod=method,CurrencyId=currency,SiteId=p.SiteId,WarehouseId=p.WarehouseId,EffectiveFrom=p.EffectiveFrom,EffectiveTo=coverageTo,IsActive=p.IsActive&&p.Status=="Approved",IsReady=issues.Count==0,StandardCostVersionId=cost?.Id,StandardCostSourceVersion=cost?.Version,Issues=issues.Select(x=>x.Code).Distinct().ToArray()};
 }
}
