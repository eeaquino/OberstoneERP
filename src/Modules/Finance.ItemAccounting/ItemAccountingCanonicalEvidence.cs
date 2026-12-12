using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.ItemAccounting;

/// <summary>Independent reconstruction directly from ten closed typed publisher streams; never reads a store or invokes a handler.</summary>
public sealed class ItemAccountingExpectedProjectionBuilder(IFrozenProjectionFactReader facts):IOwnerExpectedProjectionBuilder
{
 public string Owner=>"Finance.ItemAccounting";
 public IReadOnlyList<ProjectionSourceContract> SourceContracts=>Sources;
 public static IReadOnlyList<ProjectionSourceContract> Sources{get;}=Array.AsReadOnly(new[]
 {
  new ProjectionSourceContract("Finance.ChartOfAccounts",typeof(AccountReferenceChangedV1).FullName!,"Account"),
  new ProjectionSourceContract("Inventory.Items",typeof(PartChangedV1).FullName!,"Part"),
  new ProjectionSourceContract("Inventory.Items",typeof(ItemGroupChangedV1).FullName!,"ItemGroup"),
  new ProjectionSourceContract("Inventory.Items",typeof(ProductFamilyChangedV1).FullName!,"ProductFamily"),
  new ProjectionSourceContract("Finance.Common",typeof(ScopeReferenceChangedV1).FullName!,"Scope"),
  new ProjectionSourceContract("Inventory.Common",typeof(InventoryReferenceChangedV1).FullName!,"Warehouse"),
  new ProjectionSourceContract("Finance.Controlling",typeof(DimensionReferenceChangedV1).FullName!,"Dimension"),
  new ProjectionSourceContract("Inventory.Costing",typeof(CostingPolicyChangedV1).FullName!,"CostingPolicy"),
  new ProjectionSourceContract("Inventory.Costing",typeof(CostAdjustmentTypeChangedV1).FullName!,"AdjustmentType"),
  new ProjectionSourceContract("Finance.Common",typeof(BootstrapReferenceChangedV1).FullName!,"Currency")
 });
 public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset,CancellationToken ct=default)
 {
  ArgumentNullException.ThrowIfNull(dataset);dataset.Validate();ct.ThrowIfCancellationRequested();
  if(dataset.Binding.ConsumerOwner!=Owner || dataset.Sources.Count!=Sources.Count || !dataset.Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal)))throw new InvalidOperationException("ItemAccounting requires its closed ten publisher contracts and aliases.");
  var rows=new Dictionary<(string Storage,Guid Company,Guid Id),(CanonicalProjectionRow Row,ProjectionFactOrigin Origin)>();
  await Read<AccountReferenceChangedV1>("Account",m=>{Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);return Row("Account",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Code,m.Name,m.IsActive,m.IsPostingAllowed,m.IsControlAccount,m.CurrencyId,m.RequiresCostCenter,m.RequiresProfitCenter,m.OpenedDate,m.ClosedDate,AllowedRolesJson=JsonSerializer.Serialize(m.AllowedRoles)});});
  await Read<PartChangedV1>("Part",m=>
  {
   Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);
   return Row("Part",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Name,m.ItemType,m.ProductType,IsActive=m.SetupStatus is "Draft" or "Active",GroupId=m.ItemGroupId==Guid.Empty?(Guid?)null:m.ItemGroupId,FamilyId=m.ProductFamilyId,
    ClassificationKnown=new[]{"Purchased","Manufactured","Subcontract","Phantom","Service","Expense","Asset","Packaging","Consignment"}.Contains(m.ItemType) && new[]{"Stock","NonStock","Service"}.Contains(m.ProductType) && new[]{"Active","Runout","PhaseOut","Discontinued","OnHold"}.Contains(m.LifecycleStatus),
    IsStocked=m.ProductType=="Stock",IsManufactured=m.ItemType is "Manufactured" or "Subcontract",IsSubcontract=m.ItemType=="Subcontract",IsSellable=m.LifecycleStatus is "Active" or "Runout" or "PhaseOut",IsPurchasable=m.LifecycleStatus is "Active" or "PhaseOut"});
  });
  await Read<ItemGroupChangedV1>("ItemGroup",m=>{Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);return Row("Group",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Name,ParentId=m.ParentItemGroupId,m.IsActive});});
  await Read<ProductFamilyChangedV1>("ProductFamily",m=>{Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);return Row("Scope:ProductFamily",m.CompanyId,m.Id,m.Version,m.Timestamp,new {Kind="ProductFamily",CurrencyId=(Guid?)null,ParentId=(Guid?)null,m.IsActive});});
  await Read<ScopeReferenceChangedV1>("Scope",m=>
  {
   Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);if(m.Kind is not ("Company" or "Site") || (m.Kind=="Company" && m.Id!=m.CompanyId))throw new InvalidOperationException("Invalid source company/site facet.");
   return Row("Scope:"+m.Kind,m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Kind,CurrencyId=m.Kind=="Company"?m.CurrencyId:null,ParentId=m.Kind=="Site"?(Guid?)m.CompanyId:null,IsActive=m.IsActive && !m.IsDeleted});
  });
  await Read<InventoryReferenceChangedV1>("Warehouse",m=>
  {
   if(m.Kind!="Warehouse")return null;Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);
   return Row("Scope:Warehouse",m.CompanyId,m.Id,m.Version,m.Timestamp,new {Kind="Warehouse",CurrencyId=(Guid?)null,ParentId=m.SiteId,IsActive=m.IsActive && !m.IsDeleted});
  });
  await Read<DimensionReferenceChangedV1>("Dimension",m=>
  {
   Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);if(m.Kind is not ("CostCenter" or "ProfitCenter" or "InternalOrder"))throw new InvalidOperationException("Invalid source financial dimension facet.");
   return Row("Dimension:"+m.Kind,m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Kind,m.Code,m.Name,m.ParentId,m.EffectiveFrom,m.EffectiveTo,IsActive=m.IsActive && !m.IsDeleted});
  });
  await Read<CostingPolicyChangedV1>("CostingPolicy",m=>{Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);return Row("Costing",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.PartId,m.PartSourceVersion,Method=m.CostingMethod,m.Status,m.CurrencyId,m.SiteId,m.WarehouseId,m.EffectiveFrom,m.EffectiveTo,m.IsActive});});
  await Read<CostAdjustmentTypeChangedV1>("AdjustmentType",m=>{Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp);return Row("AdjustmentType",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Code,m.Name,m.Direction,m.RequiresApproval,m.RequiresReason,m.AllowManualAdjustment,m.AllowPhysicalInventory,m.AllowCycleCount,AllowsPositive=m.Direction=="Increase",AllowsNegative=m.Direction=="Decrease",IsActive=m.IsActive && !m.IsDeleted});});
  await Read<BootstrapReferenceChangedV1>("Currency",m=>
  {
   if(m.Kind!="Currency")return null;Audit(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,true);
   return Row("Currency",m.CompanyId,m.Id,m.Version,m.Timestamp,new {m.Code,IsActive=m.IsActive && !m.IsDeleted});
  });
  return ProjectionCanonicalEvidence.Summarize(dataset.Binding,rows.Values.Select(x=>x.Row),ct);

  CanonicalProjectionRow Row<T>(string kind,Guid company,Guid id,long version,DateTimeOffset stamp,T fields)=>new(new(Owner,kind,dataset.Binding.TenantId,company,id),version,stamp,ProjectionCanonicalEvidence.StableJson(fields));
  void Audit(Guid eventId,Guid tenant,Guid company,Guid id,long version,DateTimeOffset stamp,bool global=false)
  {
   if(eventId==Guid.Empty || tenant!=dataset.Binding.TenantId || id==Guid.Empty || version<1 || stamp==default || (global?company!=Guid.Empty:company==Guid.Empty))throw new InvalidOperationException("Source fact identity, version, audit or company does not bind to the canonical dataset.");
  }
  async Task Read<T>(string alias,Func<T,CanonicalProjectionRow?> map)where T:class,IIntegrationEvent
  {
   var phase=ProjectionFactOrigin.AuthoritativeFrozen;long position=-1;
   await foreach(var entry in facts.ReadAsync<T>(dataset,ct).WithCancellation(ct))
   {
    ct.ThrowIfCancellationRequested();
    if(entry.Fact is null || !Enum.IsDefined(entry.Origin) || entry.Origin<phase || entry.SourceAlias!=alias || entry.Position<0 || (entry.Origin==phase && entry.Position<=position) ||
     (entry.Origin==ProjectionFactOrigin.PostFreezeDelta?entry.SealId!=Guid.Empty || entry.Position<=dataset.FrozenHead || entry.Position>dataset.Binding.Head:entry.SealId==Guid.Empty) || !RebuildProofs.IsDigest(entry.PayloadDigest) || entry.PayloadDigest!=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))throw new InvalidOperationException("Unsealed, conflicting, unordered or unbounded publisher evidence.");
    phase=entry.Origin;position=entry.Position;var row=map(entry.Fact);if(row is null)continue;
    var storage=row.Key.ProjectionKind.Split(':')[0];var key=(storage,row.Key.CompanyId,row.Key.Id);
    if(rows.TryGetValue(key,out var old))
    {
     if(row.SourceVersion<old.Row.SourceVersion)continue;
     if(old.Row.Key!=row.Key)throw new InvalidOperationException("Physical source identity cannot move between projection facets.");
     if(row.SourceVersion==old.Row.SourceVersion)
     {
      var same=old.Row.SourceTimestamp.ToUniversalTime()==row.SourceTimestamp.ToUniversalTime() && old.Row.SemanticJson==row.SemanticJson;
      if(entry.Origin==ProjectionFactOrigin.PostFreezeDelta && !same)throw new InvalidOperationException("Same-version unsealed delta conflicts with canonical source evidence.");
      if(!same && entry.Origin<=old.Origin)throw new InvalidOperationException("Conflicting same-version sealed source facets.");
      if(entry.Origin==ProjectionFactOrigin.PostFreezeDelta || entry.Origin<old.Origin)continue;
     }
    }
    rows[key]=(row,entry.Origin);
   }
  }
 }
}

/// <summary>Actual comparison input is exclusively the eight owner references, never business/cache/receipts or a claimed progress head.</summary>
public sealed class ItemAccountingActualProjectionReader(IModuleStore<FinanceItemAccountingModule> store,IProjectionExecutionContext execution):IOwnerActualProjectionReader
{
 public string Owner=>"Finance.ItemAccounting";
 public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding,CancellationToken ct=default)
 {
  ArgumentNullException.ThrowIfNull(binding);binding.Validate();ct.ThrowIfCancellationRequested();var scope=execution.Current;
  if(binding.ConsumerOwner!=Owner || scope is null || scope.Owner!=Owner || !scope.ReadOnly || !scope.FixedGeneration || !scope.AllCompanies || scope.CompanyId!=Guid.Empty || scope.GenerationId!=binding.GenerationId || scope.TenantId!=binding.TenantId || scope.OperationId!=binding.OperationId || scope.ClaimNumber!=binding.ClaimNumber)throw new InvalidOperationException("Canonical actual reads require trusted read-only fixed-generation tenant-wide binding.");
  var rows=new List<CanonicalProjectionRow>();
  await Read<AccountProjection>(r=>Row("Account",r,new {r.Code,r.Name,r.IsActive,r.IsPostingAllowed,r.IsControlAccount,r.CurrencyId,r.RequiresCostCenter,r.RequiresProfitCenter,r.OpenedDate,r.ClosedDate,r.AllowedRolesJson}));
  await Read<PartProjection>(r=>Row("Part",r,new {r.Name,r.ItemType,r.ProductType,r.IsActive,r.GroupId,r.FamilyId,r.ClassificationKnown,r.IsStocked,r.IsManufactured,r.IsSubcontract,r.IsSellable,r.IsPurchasable}));
  await Read<GroupProjection>(r=>Row("Group",r,new {r.Name,r.ParentId,r.IsActive}));
  await Read<ScopeProjection>(r=>
  {
   if(r.Kind is not ("Company" or "Site" or "Warehouse" or "ProductFamily") || (r.Kind=="Company" && r.Id!=r.CompanyId))throw new InvalidOperationException("Invalid stored scope facet.");
   return Row("Scope:"+r.Kind,r,new {r.Kind,r.CurrencyId,r.ParentId,r.IsActive});
  });
  await Read<DimensionProjection>(r=>
  {
   if(r.Kind is not ("CostCenter" or "ProfitCenter" or "InternalOrder"))throw new InvalidOperationException("Invalid stored dimension facet.");
   return Row("Dimension:"+r.Kind,r,new {r.Kind,r.Code,r.Name,r.ParentId,r.EffectiveFrom,r.EffectiveTo,r.IsActive});
  });
  await Read<CostingProjection>(r=>Row("Costing",r,new {r.PartId,r.PartSourceVersion,r.Method,r.Status,r.CurrencyId,r.SiteId,r.WarehouseId,r.EffectiveFrom,r.EffectiveTo,r.IsActive}));
  await Read<AdjustmentTypeProjection>(r=>Row("AdjustmentType",r,new {r.Code,r.Name,r.Direction,r.RequiresApproval,r.RequiresReason,r.AllowManualAdjustment,r.AllowPhysicalInventory,r.AllowCycleCount,r.AllowsPositive,r.AllowsNegative,r.IsActive}));
  await Read<CurrencyProjection>(r=>Row("Currency",r,new {r.Code,r.IsActive}));
  return ProjectionCanonicalEvidence.Summarize(binding,rows,ct);

  CanonicalProjectionRow Row<T>(string kind,ProjectionEntity row,T fields)
  {
   if(kind=="Currency"?row.CompanyId!=Guid.Empty:row.CompanyId==Guid.Empty)throw new InvalidOperationException("Invalid stored company identity.");
   return new(new(Owner,kind,row.TenantId,row.CompanyId,row.Id),row.Version,row.ModifiedAt,ProjectionCanonicalEvidence.StableJson(fields));
  }
  async Task Read<T>(Func<T,CanonicalProjectionRow> map)where T:ProjectionEntity
  {
   Guid? afterCompany=null;Guid? afterId=null;
   while(true)
   {
    ct.ThrowIfCancellationRequested();var query=store.Query<T>().AsNoTracking().Where(x=>x.TenantId==binding.TenantId && x.GenerationId==binding.GenerationId);
    if(afterCompany is Guid company){var id=afterId!.Value;query=query.Where(x=>x.CompanyId.CompareTo(company)>0 || (x.CompanyId==company && x.Id.CompareTo(id)>0));}
    var page=await query.OrderBy(x=>x.CompanyId).ThenBy(x=>x.Id).Take(100).ToArrayAsync(ct);foreach(var row in page){ct.ThrowIfCancellationRequested();rows.Add(map(row));}
    if(page.Length<100)return;afterCompany=page[^1].CompanyId;afterId=page[^1].Id;
   }
  }
 }
}
