using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
// Snapshot-only consumers: no stateful downstream effects, so monotonic source-version upsert is the deduplication boundary.
public sealed class ItemsScopeReferenceHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<ScopeReferenceChangedV1>
{
    public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)=>ItemReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,r=>{r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive&&!m.IsDeleted;r.ParentId=m.Kind=="Site"?m.CompanyId:null;r.CurrencyId=m.CurrencyId;},ct,execution,m);
}
public sealed class ItemsBootstrapReferenceHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
    public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)
    {
        if(m.Kind is not ("Currency" or "Tenant")||m.CompanyId!=Guid.Empty)throw new ArgumentException("Invalid tenant bootstrap reference scope/kind.");
        return ItemReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,r=>{r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive&&!m.IsDeleted;r.DecimalPlaces=m.DecimalPlaces;},ct,execution,m);
    }
}
public sealed class ItemsInventoryReferenceHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<InventoryReferenceChangedV1>
{
    public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>ItemReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,r=>{r.Code=m.Code;r.Name=m.Name;r.IsActive=m.IsActive&&!m.IsDeleted;r.ParentId=m.WarehouseId??m.SiteId;r.SiteId=m.SiteId;r.FromUomId=m.TargetUomId;r.ToUomId=m.BaseUomId;r.PartId=m.ItemId;r.Factor=m.ConversionFactor>0?1m/m.ConversionFactor:null;r.UomClass=m.UomClass;r.DecimalPlaces=m.DecimalPlaces;r.BinType=m.BinType;r.MaxItemQuantity=m.MaxItemQuantity;},ct,execution,m);
}
public sealed class ItemsAccountingReadinessHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<PartAccountingReadinessChangedV1>
{
    public Task HandleAsync(PartAccountingReadinessChangedV1 m,CancellationToken ct=default)
    {
        // Site/warehouse readiness must never satisfy company-wide activation evidence.
        if(m.SiteId.HasValue||m.WarehouseId.HasValue)return Task.CompletedTask;
        return ItemReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Accounting",r=>{r.IsActive=true;r.IsReady=m.IsReady;r.PartSourceVersion=m.PartSourceVersion;r.PartTypeSourceVersion=m.PartTypeSourceVersion;r.Code=m.ItemType??"";r.Name=m.ProductType??"";r.CompanySourceVersion=m.CompanySourceVersion;r.CurrencyId=m.BaseCurrencyId;r.CurrencySourceVersion=m.BaseCurrencySourceVersion;r.RequiredRolesJson=System.Text.Json.JsonSerializer.Serialize(m.RequiredRoles);r.EffectiveFrom=m.EffectiveDate;r.EffectiveTo=m.EffectiveDate.AddDays(1);r.Detail=string.Join(',',m.IssueCodes);},ct,execution,m);
    }
}
public sealed class ItemsCostReadinessHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<OberstoneERP.Modules.Inventory.Costing.Contracts.CostReadinessChangedV1>
{
    public Task HandleAsync(OberstoneERP.Modules.Inventory.Costing.Contracts.CostReadinessChangedV1 m,CancellationToken ct=default)
    {
        if(m.SiteId.HasValue||m.WarehouseId.HasValue)return Task.CompletedTask;
        return ItemReferenceWriter.Upsert(store,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Costing",r=>{r.PartId=m.PartId;r.IsActive=m.IsActive;r.IsReady=m.IsReady;r.PartSourceVersion=m.PartSourceVersion;r.EffectiveFrom=m.EffectiveFrom;r.EffectiveTo=m.EffectiveTo;r.Code=m.CostingMethod;r.Detail=string.Join(',',m.Issues);},ct,execution,m);
    }
}
public sealed class ItemsMethodReadinessHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null) : IIntegrationEventHandler<OberstoneERP.Modules.Manufacturing.Engineering.Contracts.MethodReadinessChangedV1>
{
    public Task HandleAsync(OberstoneERP.Modules.Manufacturing.Engineering.Contracts.MethodReadinessChangedV1 m,CancellationToken ct=default)
    {
        return ItemMethodReferenceWriter.Upsert(store,m,"Readiness",m.PartId,m.RevisionId,m.SiteId,r=>{r.IsReady=m.IsReady;r.ReadyPartSourceVersion=m.PartSourceVersion;r.ReadyRevisionSourceVersion=m.RevisionSourceVersion;r.ReadinessEvidenceJson=System.Text.Json.JsonSerializer.Serialize(m.Evidence);r.IssueCodes=string.Join(',',m.IssueCodes);r.ReadinessObservedAt=DateTimeOffset.UtcNow;},ct,execution);
    }
}
internal static class ItemReferenceWriter
{
    internal static Task Upsert(IModuleStore<InventoryItemsModule> store,Guid tenant,Guid company,Guid id,long version,DateTimeOffset observed,string kind,Action<ItemReference> apply,CancellationToken ct,IProjectionExecutionContext? execution,IIntegrationEvent actualMessage)
    {
        if(tenant==Guid.Empty||id==Guid.Empty||version<=0||string.IsNullOrWhiteSpace(kind)||company==Guid.Empty&&kind is not ("Uom" or "Conversion" or "Currency" or "Tenant"))throw new ArgumentException("Invalid reference snapshot scope.");
        var scope=ItemProjectionExecution.RequireWritable(execution,tenant,company);
        return store.WriteAsync(async token=>
        {
            var row=store.Query<ItemReference>().SingleOrDefault(x=>x.Id==id&&x.TenantId==tenant&&x.CompanyId==company&&(scope==null||x.GenerationId==scope.GenerationId));
            if(row!=null&&(row.TenantId!=tenant||row.CompanyId!=company||row.Kind!=kind))throw new InvalidOperationException("Reference identity cannot change owner scope/kind.");
            if(row!=null&&(row.SourceVersion>version||row.SourceVersion==version&&!ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Inventory.Items",actualMessage)))return false;
            if(row==null){row=new ItemReference{Id=id,GenerationId=scope?.GenerationId??ProjectionGenerations.Legacy,TenantId=tenant,CompanyId=company,Kind=kind,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow};store.Add(row);}else row.Version++;
            apply(row);row.SourceVersion=version;row.ObservedAt=observed;row.ModifiedAt=DateTimeOffset.UtcNow;await store.SaveChangesAsync(token);return true;
        },ct);
    }
}

