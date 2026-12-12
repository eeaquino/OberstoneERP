using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;
internal static class DimensionPublisher
{
 // Pure owner-local readiness shared by live publication and frozen derived reconciliation.
 internal static async Task<bool> ReferenceReady(IModuleStore<FinanceControllingModule> store, Guid tenant, Guid company,
  string kind, DimensionRow row, CancellationToken ct, Guid? generation, bool frozen = false)
 {
  async Task<bool> Reference(string referenceKind, Guid referenceCompany, Guid id) =>
   await store.Query<ControllingReference>().AsNoTracking().AnyAsync(x => x.TenantId == tenant && x.CompanyId == referenceCompany &&
    (!generation.HasValue || x.GenerationId == generation) && x.Kind == referenceKind && x.Id == id && x.IsActive && !x.IsDeleted, ct);
  async Task<bool> Cost(Guid id, bool posting)
  {
   var query = store.Query<CostCenter>();
   if (frozen) query = query.IgnoreQueryFilters();
   var parent = await query.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.TenantId == tenant && x.CompanyId == company, ct);
   if (frozen && parent is not null && parent.Version <= 0) throw new InvalidOperationException("FrozenSourceUnknown: Own parent source version is unknown.");
   return parent is not null && parent.IsActive && !parent.IsDeleted && (!posting || parent.AllowPosting);
  }
  var ready = await Reference("Company", company, company);
  if (row.SiteId.HasValue) ready &= await Reference("Site", company, row.SiteId.Value);
  if (kind == "InternalOrder")
  {
   ready &= row.CurrencyId.HasValue && await Reference("Currency", Guid.Empty, row.CurrencyId.Value);
   foreach (var id in new[] { row.ResponsibleCostCenterId, row.SettlementCostCenterId })
    if (id.HasValue) ready &= await Cost(id.Value, true);
  }
  if (row.ParentId.HasValue)
  {
   if (kind == "CostCenter") ready &= await Cost(row.ParentId.Value, false);
   else
   {
    var query = store.Query<ProfitCenter>();
    if (frozen) query = query.IgnoreQueryFilters();
    var parent = await query.AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.ParentId && x.TenantId == tenant && x.CompanyId == company, ct);
    if (frozen && parent is not null && parent.Version <= 0) throw new InvalidOperationException("FrozenSourceUnknown: Own parent source version is unknown.");
    ready &= parent is not null && parent.IsActive && !parent.IsDeleted;
   }
  }
  return ready;
 }
 public static async Task Publish(IModuleStore<FinanceControllingModule> store,Guid tenant,Guid company,string kind,DimensionRow row,CancellationToken ct,Guid? causation=null,Guid? correlation=null,Guid? generation=null)
 {
  var ready=await ReferenceReady(store,tenant,company,kind,row,ct,generation);
  await store.PublishAsync(new DimensionReferenceChangedV1{TenantId=tenant,CompanyId=company,Id=row.Id,Version=row.Version,Kind=kind,Code=row.Code,Name=row.Name,IsActive=row.IsActive&&row.AllowPosting&&ready,IsDeleted=row.IsDeleted,EffectiveFrom=DimensionService.Date(row.From),EffectiveTo=DimensionService.Date(row.To),ParentId=row.ParentId,CausationId=causation,CorrelationId=correlation},ct);
 }
 public static async Task Invalidate(IModuleStore<FinanceControllingModule> store,Guid tenant,Guid company,Guid id,string kind,Guid eventId,CancellationToken ct,Guid generation)
 {
  // Reference changes are owner-local writes: increment source versions and republish atomically.
  var costs=await store.Query<CostCenter>().Where(x=>x.TenantId==tenant&&(kind=="Company"?x.CompanyId==company:kind=="Site"?x.CompanyId==company&&x.SiteId==id:false)).ToListAsync(ct);
  var profits=await store.Query<ProfitCenter>().Where(x=>x.TenantId==tenant&&(kind=="Company"?x.CompanyId==company:kind=="Site"?x.CompanyId==company&&x.SiteId==id:false)).ToListAsync(ct);
  var orders=await store.Query<InternalOrder>().Where(x=>x.TenantId==tenant&&(kind=="Company"?x.CompanyId==company:kind=="Site"?x.CompanyId==company&&x.SiteId==id:x.CurrencyId==id)).ToListAsync(ct);
  foreach(var x in costs){x.Version=checked(x.Version+1);x.ModifiedAt=DateTime.UtcNow;x.ModifiedBy=null;}
  foreach(var x in profits){x.Version=checked(x.Version+1);x.ModifiedAt=DateTime.UtcNow;x.ModifiedBy=null;}
  foreach(var x in orders){x.Version=checked(x.Version+1);x.ModifiedAt=DateTime.UtcNow;x.ModifiedBy=null;}
  await store.SaveChangesAsync(ct);
  foreach(var x in costs)await Publish(store,x.TenantId,x.CompanyId,"CostCenter",new(){Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,SiteId=x.SiteId,ParentId=x.ParentCostCenterId,From=x.ValidFrom,To=x.ValidTo},ct,eventId,generation:generation);
  foreach(var x in profits)await Publish(store,x.TenantId,x.CompanyId,"ProfitCenter",new(){Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,SiteId=x.SiteId,ParentId=x.ParentProfitCenterId,From=x.ValidFrom,To=x.ValidTo},ct,eventId,generation:generation);
  foreach(var x in orders)await Publish(store,x.TenantId,x.CompanyId,"InternalOrder",new(){Id=x.Id,Version=x.Version,Code=x.OrderNumber,Name=x.Name,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,SiteId=x.SiteId,CurrencyId=x.CurrencyId,ResponsibleCostCenterId=x.ResponsibleCostCenterId,SettlementCostCenterId=x.SettlementCostCenterId,From=x.PlannedStartDate,To=x.PlannedEndDate},ct,eventId,generation:generation);
 }
}
