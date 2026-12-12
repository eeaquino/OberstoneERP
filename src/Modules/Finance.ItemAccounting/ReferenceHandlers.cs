using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class ReferenceWriter(IModuleStore<FinanceItemAccountingModule> store,AccountingService accounting,IProjectionExecutionContext? execution=null)
{
 public Task ApplyAsync<T>(Guid eventId,Guid tenant,Guid company,Guid id,long version,string handler,Action<T> update,CancellationToken ct,IIntegrationEvent? actualMessage=null) where T:ProjectionEntity,new()
 {
  if(execution?.Current?.ReadOnly==true)throw new InvalidOperationException("Projection export scopes are read-only.");
  var generation=execution?.Current?.GenerationId;
  return store.WriteAsync(async token=>
 {
  if(eventId==Guid.Empty || tenant==Guid.Empty || company==Guid.Empty || id==Guid.Empty || version<=0)throw new InvalidOperationException("Invalid company-scoped reference envelope.");
  var receipt=await store.Query<HandlerReceipt>().SingleOrDefaultAsync(x=>x.TenantId==tenant && x.CompanyId==company && (!generation.HasValue || x.GenerationId==generation.Value) && x.Handler==handler && x.EventId==eventId,token);
  if(receipt is not null){if(receipt.TenantId!=tenant || receipt.CompanyId!=company)throw new InvalidOperationException("Duplicate envelope crossed scope.");return false;}
  var row=await store.Query<T>().SingleOrDefaultAsync(x=>x.TenantId==tenant && x.CompanyId==company && (!generation.HasValue || x.GenerationId==generation.Value) && x.Id==id,token);
  if(row is not null && (row.TenantId!=tenant || row.CompanyId!=company))throw new InvalidOperationException("Reference identity crossed scope.");
  if(row is null || version>row.Version || (version==row.Version && actualMessage is not null && ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Finance.ItemAccounting",actualMessage)))
  {
   if(row is null) {row=new T{Id=id,TenantId=tenant,CompanyId=company,CreatedAt=DateTimeOffset.UtcNow};if(generation.HasValue)row.GenerationId=generation.Value;store.Add(row);}
   update(row);row.Version=version;row.ModifiedAt=actualMessage?.Timestamp??DateTimeOffset.UtcNow;
   await store.SaveChangesAsync(token);
   if(execution?.Current?.IsStandby!=true)await accounting.InvalidateAsync(tenant,company,token);
  }
  var newReceipt=new HandlerReceipt{Id=Guid.CreateVersion7(),TenantId=tenant,CompanyId=company,EventId=eventId,Handler=handler,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow};
  if(generation.HasValue)newReceipt.GenerationId=generation.Value;store.Add(newReceipt);
  await store.SaveChangesAsync(token);return true;
 },ct);
 }
}
public sealed class DimensionReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1>
{
 public Task HandleAsync(OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind is not ("CostCenter" or "ProfitCenter" or "InternalOrder"))throw new InvalidOperationException("Unknown financial dimension kind.");
  return writer.ApplyAsync<DimensionProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(DimensionReferenceHandler),x=>{x.Kind=m.Kind;x.Code=m.Code;x.Name=m.Name;x.ParentId=m.ParentId;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.IsActive=m.IsActive && !m.IsDeleted;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
 }
}
public sealed class CostingPolicyReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<OberstoneERP.Modules.Inventory.Costing.Contracts.CostingPolicyChangedV1>
{
 public Task HandleAsync(OberstoneERP.Modules.Inventory.Costing.Contracts.CostingPolicyChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<CostingProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(CostingPolicyReferenceHandler),x=>{x.PartId=m.PartId;x.PartSourceVersion=m.PartSourceVersion;x.Method=m.CostingMethod;x.Status=m.Status;x.CurrencyId=m.CurrencyId;x.SiteId=m.SiteId;x.WarehouseId=m.WarehouseId;x.EffectiveFrom=m.EffectiveFrom;x.EffectiveTo=m.EffectiveTo;x.IsActive=m.IsActive;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
public sealed class AccountReferenceHandler(ReferenceWriter writer) : IIntegrationEventHandler<AccountReferenceChangedV1>
{
 public Task HandleAsync(AccountReferenceChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<AccountProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(AccountReferenceHandler),x=>{x.Code=m.Code;x.Name=m.Name;x.IsActive=m.IsActive;x.IsPostingAllowed=m.IsPostingAllowed;x.IsControlAccount=m.IsControlAccount;x.CurrencyId=m.CurrencyId;x.OpenedDate=m.OpenedDate;x.ClosedDate=m.ClosedDate;x.RequiresCostCenter=m.RequiresCostCenter;x.RequiresProfitCenter=m.RequiresProfitCenter;x.AllowedRolesJson=JsonSerializer.Serialize(m.AllowedRoles);x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
public sealed class PartReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<PartChangedV1>
{
 public Task HandleAsync(PartChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<PartProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(PartReferenceHandler),x=>{x.Name=m.Name;x.ItemType=m.ItemType;x.ProductType=m.ProductType;x.IsActive=m.SetupStatus is "Draft" or "Active";x.GroupId=m.ItemGroupId==Guid.Empty?null:m.ItemGroupId;x.FamilyId=m.ProductFamilyId;x.ClassificationKnown=new[]{"Purchased","Manufactured","Subcontract","Phantom","Service","Expense","Asset","Packaging","Consignment"}.Contains(m.ItemType) && new[]{"Stock","NonStock","Service"}.Contains(m.ProductType) && new[]{"Active","Runout","PhaseOut","Discontinued","OnHold"}.Contains(m.LifecycleStatus);x.IsStocked=m.ProductType=="Stock";x.IsManufactured=m.ItemType is "Manufactured" or "Subcontract";x.IsSubcontract=m.ItemType=="Subcontract";x.IsSellable=m.LifecycleStatus is "Active" or "Runout" or "PhaseOut";x.IsPurchasable=m.LifecycleStatus is "Active" or "PhaseOut";x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
public sealed class ItemGroupReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<ItemGroupChangedV1>
{
 public Task HandleAsync(ItemGroupChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<GroupProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(ItemGroupReferenceHandler),x=>{x.Name=m.Name;x.ParentId=m.ParentItemGroupId;x.IsActive=m.IsActive;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
public sealed class ProductFamilyReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<ProductFamilyChangedV1>
{
 public Task HandleAsync(ProductFamilyChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<ScopeProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(ProductFamilyReferenceHandler),x=>{x.Kind="ProductFamily";x.CurrencyId=null;x.ParentId=null;x.IsActive=m.IsActive;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
public sealed class ScopeReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<ScopeReferenceChangedV1>
{
 public Task HandleAsync(ScopeReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind is not ("Company" or "Site"))throw new InvalidOperationException("Unknown scope kind.");
  if(m.Kind=="Company" && m.CompanyId!=m.Id)throw new InvalidOperationException("Company envelope mismatch.");
  return writer.ApplyAsync<ScopeProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(ScopeReferenceHandler),x=>{x.Kind=m.Kind;x.CurrencyId=m.Kind=="Company"?m.CurrencyId:null;x.IsActive=m.IsActive && !m.IsDeleted;x.ParentId=m.Kind=="Site"?m.CompanyId:null;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
 }
}
public sealed class WarehouseReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<InventoryReferenceChangedV1>
{
 public Task HandleAsync(InventoryReferenceChangedV1 m,CancellationToken ct=default)=>m.Kind!="Warehouse"?Task.CompletedTask:writer.ApplyAsync<ScopeProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(WarehouseReferenceHandler),x=>{x.Kind="Warehouse";x.CurrencyId=null;x.IsActive=m.IsActive && !m.IsDeleted;x.ParentId=m.SiteId;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
