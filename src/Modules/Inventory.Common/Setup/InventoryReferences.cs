using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Common.Setup;

public sealed class InventoryScopeReference : ProjectionEntity
{
    public string Kind {get;set;}="";
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public bool IsDeleted {get;set;}
    public DateTimeOffset ObservedAt {get;set;}
    public string? TimeZoneId {get;set;}
}
public sealed class InventoryPartReference : ProjectionEntity
{
    public Guid BaseUomId {get;set;}
    public string PartNumber {get;set;}="";
    public string SetupStatus {get;set;}="";
    public DateTimeOffset ObservedAt {get;set;}
}
/// <summary>Monotonic full-snapshot upsert. Equal versions require trusted sealed standby provenance; stale versions are always no-op. No business side effects.</summary>
public sealed class InventoryScopeReferenceHandler(IModuleStore<InventoryCommonModule> store, IProjectionExecutionContext? context = null) : IIntegrationEventHandler<ScopeReferenceChangedV1>
{
    public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)
    {
        if(m.EventId==Guid.Empty||m.TenantId==Guid.Empty||m.CompanyId==Guid.Empty||m.Id==Guid.Empty||m.Version<1||m.Kind is not ("Company" or "Site")||(m.Kind=="Company"&&m.Id!=m.CompanyId))throw new InvalidOperationException("Invalid scoped reference snapshot.");
        return store.WriteAsync(async token=>
        {
            var r=await store.Query<InventoryScopeReference>().SingleOrDefaultAsync(x=>x.Id==m.Id,token);
            if(r!=null&&(r.TenantId!=m.TenantId||r.CompanyId!=m.CompanyId||r.Kind!=m.Kind)) throw new InvalidOperationException("Scope identity cannot move between tenants/companies/kinds.");
            if(r!=null&&(r.Version>m.Version||(r.Version==m.Version&&!ProjectionSourceGuards.AllowEqualVersionCorrection(context,"Inventory.Common",m))))return false;
            if(r==null){r=new InventoryScopeReference{Id=m.Id,TenantId=m.TenantId,CompanyId=m.CompanyId,Kind=m.Kind};store.Add(r);}
            r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive;r.IsDeleted=m.IsDeleted;r.TimeZoneId=m.TimeZoneId;r.Version=m.Version;r.ModifiedAt=m.Timestamp;r.ObservedAt=DateTimeOffset.UtcNow;
            await store.SaveChangesAsync(token);return true;
        },ct);
    }
}
public sealed class InventoryPartReferenceHandler(IModuleStore<InventoryCommonModule> store, IProjectionExecutionContext? context = null) : IIntegrationEventHandler<PartChangedV1>
{
    public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)
    {
        if(m.EventId==Guid.Empty||m.TenantId==Guid.Empty||m.CompanyId==Guid.Empty||m.Id==Guid.Empty||m.BaseUomId==Guid.Empty||m.Version<1)throw new InvalidOperationException("Invalid part reference snapshot.");
        return store.WriteAsync(async token=>
        {
            var r=await store.Query<InventoryPartReference>().SingleOrDefaultAsync(x=>x.Id==m.Id,token);
            if(r!=null&&(r.TenantId!=m.TenantId||r.CompanyId!=m.CompanyId))throw new InvalidOperationException("Part scope cannot move.");
            if(r!=null&&(r.Version>m.Version||(r.Version==m.Version&&!ProjectionSourceGuards.AllowEqualVersionCorrection(context,"Inventory.Common",m))))return false;
            if(r==null){r=new InventoryPartReference{Id=m.Id,TenantId=m.TenantId,CompanyId=m.CompanyId};store.Add(r);}
            r.PartNumber=m.PartNumber;r.SetupStatus=m.SetupStatus;r.BaseUomId=m.BaseUomId;r.IsActive=m.IsActive;r.Version=m.Version;r.ModifiedAt=m.Timestamp;r.ObservedAt=DateTimeOffset.UtcNow;
            await store.SaveChangesAsync(token);return true;
        },ct);
    }
}
