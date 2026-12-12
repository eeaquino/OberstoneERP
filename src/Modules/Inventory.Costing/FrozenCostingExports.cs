using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Entities;

namespace OberstoneERP.Modules.Inventory.Costing;

public sealed class CostingSourceExporter(IModuleStore<InventoryCostingModule> store,IProjectionExecutionContext execution):IFrozenReferenceExporter
{
 public string Owner=>"Inventory.Costing";
 public IReadOnlyCollection<Type> ContractTypes {get;}=Array.AsReadOnly(new[]{typeof(CostingPolicyChangedV1),typeof(CostAdjustmentTypeChangedV1)});
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken cancellationToken)
 {
  FrozenCostingBoundary.Require(request,execution,ProjectionExecutionKind.FrozenExport);
  Guid? after=null;
  while(true)
  {
   cancellationToken.ThrowIfCancellationRequested();
   var query=store.Query<PartCostingPolicy>().IgnoreQueryFilters().Where(x=>x.TenantId==request.TenantId);
   if(after is {} cursor)query=query.Where(x=>x.Id.CompareTo(cursor)>0);
   var rows=query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToList();if(rows.Count==0)break;
   foreach(var row in rows)
   {
    cancellationToken.ThrowIfCancellationRequested();var timestamp=FrozenCostingBoundary.PolicyAudit(row);
    var reader=new CostingService(store,row.TenantId,row.CompanyId);var effective=reader.ResolveOwnedMaster(row);
    var key=$"Policy/{row.CompanyId:D}/{row.Id:D}";
    var fact=new CostingPolicyChangedV1{EventId=FrozenReferenceIdentity.EventId(request.ExportId,Owner,key,row.ReadinessVersion,typeof(CostingPolicyChangedV1).FullName!),Timestamp=timestamp,TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.ReadinessVersion,PartId=row.PartId,PartSourceVersion=row.PartSourceVersion,PolicyId=row.Id,PolicyVersion=row.Version,CostingMethod=effective?.CostingMethod??row.CostingMethod,CurrencyId=effective?.CurrencyId??row.CurrencyId,SiteId=row.SiteId,WarehouseId=row.WarehouseId,EffectiveFrom=row.EffectiveFrom,EffectiveTo=row.EffectiveTo,IsActive=row.IsActive&&row.Status=="Approved"&&effective!=null,Status=row.Status};
    await writer.WriteAsync(fact,key,row.ReadinessVersion,cancellationToken);
   }
   after=rows[^1].Id;
  }
  after=null;
  while(true)
  {
   cancellationToken.ThrowIfCancellationRequested();
   var query=store.Query<CostAdjustmentType>().IgnoreQueryFilters().Where(x=>x.TenantId==request.TenantId);
   if(after is {} cursor)query=query.Where(x=>x.Id.CompareTo(cursor)>0);
   var rows=query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToList();if(rows.Count==0)break;
   foreach(var row in rows)
   {
    cancellationToken.ThrowIfCancellationRequested();var timestamp=FrozenCostingBoundary.AdjustmentAudit(row);var key=$"AdjustmentType/{row.CompanyId:D}/{row.Id:D}";
    var fact=new CostAdjustmentTypeChangedV1{EventId=FrozenReferenceIdentity.EventId(request.ExportId,Owner,key,row.Version,typeof(CostAdjustmentTypeChangedV1).FullName!),Timestamp=timestamp,TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,Code=row.Code,Name=row.Name,Direction=row.Direction.ToString(),RequiresApproval=row.RequiresApproval,RequiresReason=row.RequiresReason,AllowPhysicalInventory=row.AllowPhysicalInventory,AllowCycleCount=row.AllowCycleCount,AllowManualAdjustment=row.AllowManualAdjustment,SortOrder=row.SortOrder,IsActive=row.IsActive&&!row.IsDeleted,IsDeleted=row.IsDeleted};
    await writer.WriteAsync(fact,key,row.Version,cancellationToken);
   }
   after=rows[^1].Id;
  }
  // StandardCostVersion has no genuine published economic snapshot contract. Never invent one.
 }
}

public sealed class CostingDerivedReadinessExporter(IModuleStore<InventoryCostingModule> store,IProjectionExecutionContext execution):IFrozenDerivedReferenceExporter
{
 public string Owner=>"Inventory.Costing";
 public IReadOnlyCollection<Type> ContractTypes {get;}=Array.AsReadOnly(new[]{typeof(CostReadinessChangedV1)});
 // ComputeFrozenReadiness/Validate/ResolveCore read ONLY foreign part and company/site/currency/UOM/warehouse refs.
 // Immutable approved costs and policy inheritance are own masters, not foreign DAG dependencies.
 public IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies {get;}=Array.AsReadOnly(new[]
 {
  new FrozenProjectionReadDependency("Inventory.Items",typeof(OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Inventory.Common",typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen)
 });
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken cancellationToken)
 {
  FrozenCostingBoundary.Require(request,execution,ProjectionExecutionKind.DerivedExportReconciliation);
  Guid? after=null;
  while(true)
  {
   cancellationToken.ThrowIfCancellationRequested();
   var query=store.Query<PartCostingPolicy>().IgnoreQueryFilters().Where(x=>x.TenantId==request.TenantId);
   if(after is {} cursor)query=query.Where(x=>x.Id.CompareTo(cursor)>0);
   var rows=query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToList();if(rows.Count==0)break;
   foreach(var row in rows)
   {
    cancellationToken.ThrowIfCancellationRequested();var timestamp=FrozenCostingBoundary.PolicyAudit(row);
    var fact=new CostingService(store,row.TenantId,row.CompanyId).ComputeFrozenReadiness(row,timestamp);
    var key=$"Readiness/{row.CompanyId:D}/{row.Id:D}";
    fact=fact with{EventId=FrozenReferenceIdentity.EventId(request.ExportId,Owner,key,row.ReadinessVersion,typeof(CostReadinessChangedV1).FullName!)};
    await writer.WriteAsync(fact,key,row.ReadinessVersion,cancellationToken);
   }
   after=rows[^1].Id;
  }
 }
}

internal static class FrozenCostingBoundary
{
 internal static void Require(FrozenExportRequest request,IProjectionExecutionContext execution,ProjectionExecutionKind kind)
 {
  var current=execution.Current;
  if(request.Owner!="Inventory.Costing"||request.OperationId==Guid.Empty||request.ExportId==Guid.Empty||request.TenantId==Guid.Empty||request.GenerationId==Guid.Empty||request.ClaimNumber<=0||request.ChunkSize is <1 or >100||current==null||current.Owner!=request.Owner||current.Kind!=kind||!current.ReadOnly||!current.AllCompanies||current.TenantId!=request.TenantId||current.GenerationId!=request.GenerationId||current.OperationId!=request.OperationId||current.ClaimNumber!=request.ClaimNumber)
   throw new InvalidOperationException("Frozen costing export requires the exact infrastructure-installed read-only tenant/all-companies scope and a 1..100 chunk size.");
 }
 internal static DateTimeOffset PolicyAudit(PartCostingPolicy row)
 {
  if(row.Id==Guid.Empty||row.TenantId==Guid.Empty||row.CompanyId==Guid.Empty||row.PartId==Guid.Empty||row.Version<=0||row.ReadinessVersion<=0||row.PartSourceVersion<=0||row.Mode is not ("Override" or "Inherit")||row.Status is not ("Draft" or "Approved" or "Archived")||row.CreatedBy==Guid.Empty||row.CreatedAt==default||row.CreatedAt.Offset!=TimeSpan.Zero||row.ModifiedAt!=default&&(row.ModifiedAt.Offset!=TimeSpan.Zero||row.ModifiedBy==Guid.Empty||row.ModifiedAt<row.CreatedAt)||row.EffectiveTo<=row.EffectiveFrom)
   throw new InvalidOperationException("Frozen policy source identity, actual version, effectivity and stored UTC audit must be valid.");
  if(row.Status=="Approved"&&(!row.ApprovedBy.HasValue||row.ApprovedBy==Guid.Empty||row.ApprovedAt==null||row.ApprovedAt==default(DateTimeOffset)||row.ApprovedAt.Value.Offset!=TimeSpan.Zero))throw new InvalidOperationException("Approved policy requires its actual stored approval audit.");
  return row.ModifiedAt==default?row.CreatedAt:row.ModifiedAt;
 }
 internal static DateTimeOffset AdjustmentAudit(CostAdjustmentType row)
 {
  if(row.Id==Guid.Empty||row.TenantId==Guid.Empty||row.CompanyId==Guid.Empty||row.Version<=0||row.CreatedBy==Guid.Empty||!Utc(row.CreatedAt)||row.ModifiedAt.HasValue&&(!Utc(row.ModifiedAt.Value)||row.ModifiedBy is null||row.ModifiedBy==Guid.Empty||row.ModifiedAt<row.CreatedAt)||!Enum.IsDefined(row.Direction)||string.IsNullOrWhiteSpace(row.Code)||string.IsNullOrWhiteSpace(row.Name)||row.SortOrder<0)
   throw new InvalidOperationException("Frozen adjustment source identity, actual version and stored UTC audit must be valid.");
  if(row.IsDeleted&&(!row.DeletedAt.HasValue||!Utc(row.DeletedAt.Value)||row.DeletedBy is null||row.DeletedBy==Guid.Empty||string.IsNullOrWhiteSpace(row.ArchiveReason)))throw new InvalidOperationException("Adjustment tombstone requires its actual stored deletion audit.");
  return new DateTimeOffset(DateTime.SpecifyKind(row.ModifiedAt??row.CreatedAt,DateTimeKind.Utc));
 }
 static bool Utc(DateTime value)=>value!=default&&value.Kind!=DateTimeKind.Local;
}
