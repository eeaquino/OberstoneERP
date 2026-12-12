using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;

namespace OberstoneERP.Modules.Inventory.Costing;

/// <summary>Independent typed publisher reconstruction. No store, handlers, receipts, business masters or observed rows.</summary>
public sealed class CostingExpectedProjectionBuilder(IFrozenProjectionFactReader facts):IOwnerExpectedProjectionBuilder
{
 public string Owner=>"Inventory.Costing";
 public IReadOnlyList<ProjectionSourceContract> SourceContracts=>Sources;
 public static IReadOnlyList<ProjectionSourceContract> Sources {get;}=Array.AsReadOnly(new[]
 {
  new ProjectionSourceContract("Inventory.Items",typeof(PartChangedV1).FullName!,"Part"),
  new ProjectionSourceContract("Finance.Common",typeof(ScopeReferenceChangedV1).FullName!,"Scope"),
  new ProjectionSourceContract("Finance.Common",typeof(BootstrapReferenceChangedV1).FullName!,"Bootstrap"),
  new ProjectionSourceContract("Inventory.Common",typeof(InventoryReferenceChangedV1).FullName!,"Inventory"),
  new ProjectionSourceContract("Manufacturing.BillOfMaterials",typeof(BomVersionReleasedV1).FullName!,"BomRelease"),
  new ProjectionSourceContract("Manufacturing.Routing",typeof(RoutingVersionReleasedV1).FullName!,"RoutingRelease"),
  new ProjectionSourceContract("Manufacturing.Engineering",typeof(ManufacturingMethodReleasedV1).FullName!,"MethodRelease"),
  new ProjectionSourceContract("Manufacturing.Engineering",typeof(ManufacturingMethodObsoletedV1).FullName!,"MethodRetire"),
  new ProjectionSourceContract("Manufacturing.Common",typeof(ManufacturingCostRateChangedV1).FullName!,"Rate")
 });
 sealed record Entry(IIntegrationEvent Fact,ProjectionFactOrigin Origin,long Position,string Alias);
 sealed record Image(string Kind,Guid Company,Guid Id,long Version,DateTimeOffset Timestamp,object Fields,ProjectionFactOrigin Origin);
 public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset,CancellationToken ct=default)
 {
  dataset.Validate();ct.ThrowIfCancellationRequested();
  if(dataset.Binding.ConsumerOwner!=Owner||dataset.Sources.Count!=Sources.Count||!dataset.Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal)))throw new InvalidOperationException("Costing requires its closed nine typed publisher-source manifest.");
  var entries=new List<Entry>();
  await Read<PartChangedV1>("Part");await Read<ScopeReferenceChangedV1>("Scope");await Read<BootstrapReferenceChangedV1>("Bootstrap");await Read<InventoryReferenceChangedV1>("Inventory");await Read<BomVersionReleasedV1>("BomRelease");await Read<RoutingVersionReleasedV1>("RoutingRelease");await Read<ManufacturingMethodReleasedV1>("MethodRelease");await Read<ManufacturingMethodObsoletedV1>("MethodRetire");await Read<ManufacturingCostRateChangedV1>("Rate");
  var rows=new Dictionary<(string Table,Guid Company,Guid Id),Image>();
  var frozenCoordinates=new HashSet<(string Alias,Guid Company,Guid Id,long Version,ProjectionFactOrigin Origin)>();
  foreach(var entry in entries.OrderBy(x=>x.Origin).ThenBy(x=>x.Position).ThenBy(x=>x.Alias,StringComparer.Ordinal))
  {
   ct.ThrowIfCancellationRequested();var m=entry.Fact;
   var sourceIdentity=m switch
   {
    PartChangedV1 p=>(p.CompanyId,p.Id,p.Version),ScopeReferenceChangedV1 s=>(s.CompanyId,s.Id,s.Version),BootstrapReferenceChangedV1 b=>(b.CompanyId,b.Id,b.Version),InventoryReferenceChangedV1 i=>(i.CompanyId,i.Id,i.Version),ManufacturingCostRateChangedV1 r=>(r.CompanyId,r.Id,r.Version),BomVersionReleasedV1 b=>(b.CompanyId,b.Id,b.Version),RoutingVersionReleasedV1 r=>(r.CompanyId,r.Id,r.Version),ManufacturingMethodReleasedV1 method=>(method.CompanyId,method.Id,method.Version),ManufacturingMethodObsoletedV1 retired=>(retired.CompanyId,retired.Id,retired.Version),_=>throw new InvalidOperationException("Unknown costing publisher contract.")
   };
   if(entry.Origin!=ProjectionFactOrigin.PostFreezeDelta&&!frozenCoordinates.Add((entry.Alias,sourceIdentity.CompanyId,sourceIdentity.Id,sourceIdentity.Version,entry.Origin)))throw new InvalidOperationException("Duplicate same-phase sealed costing source facet identity.");
   switch(m)
   {
    case PartChangedV1 p:
    {
     Audit(p.EventId,p.TenantId,p.Id,p.Version,p.Timestamp);if(p.CompanyId==Guid.Empty||p.BaseUomId==Guid.Empty)throw new InvalidOperationException("Invalid canonical part source scope/UOM.");
     var key=("Part",p.CompanyId,p.Id);rows.TryGetValue(key,out var old);var prior=old?.Fields as CostingCanonicalPart;
     if(!Accept(old,p.Version,entry.Origin))break;
     var identity=entry.Origin!=ProjectionFactOrigin.PostFreezeDelta||prior==null||prior.BaseUomId!=p.BaseUomId||prior.ItemType!=p.ItemType||prior.ProductType!=p.ProductType||prior.SerialTracking!=p.SerialTracking||prior.LotTracking!=p.LotTracking||prior.RevisionControl!=p.RevisionControl?p.Version:prior.CostingIdentityVersion;
     Put(key,"Part",p.Version,p.Timestamp,new CostingCanonicalPart(p.Version,identity,p.ProductType,p.SerialTracking,p.LotTracking,p.RevisionControl,p.PartNumber,p.Name,p.ItemType,p.SetupStatus,p.LifecycleStatus,p.BaseUomId,p.SetupStatus!="Archived"),entry.Origin);break;
    }
    case ScopeReferenceChangedV1 s:
     Audit(s.EventId,s.TenantId,s.Id,s.Version,s.Timestamp);if(s.CompanyId==Guid.Empty||s.Kind=="Company"&&s.Id!=s.CompanyId)throw new InvalidOperationException("Invalid canonical company/site scope.");
     if(s.Kind is "Company" or "Site")Catalog(s.CompanyId,s.Id,s.Version,s.Timestamp,new(s.Version,s.Kind,s.Kind=="Site"?s.CompanyId:null,s.Kind=="Company"?s.CurrencyId:null,s.IsActive&&!s.IsDeleted),entry.Origin);break;
    case BootstrapReferenceChangedV1 b:
     Audit(b.EventId,b.TenantId,b.Id,b.Version,b.Timestamp);if(b.Kind=="Currency"){if(b.CompanyId!=Guid.Empty)throw new InvalidOperationException("Currency source must be tenant-global.");Catalog(b.CompanyId,b.Id,b.Version,b.Timestamp,new(b.Version,"Currency",null,null,b.IsActive&&!b.IsDeleted),entry.Origin);}break;
    case InventoryReferenceChangedV1 i:
     Audit(i.EventId,i.TenantId,i.Id,i.Version,i.Timestamp);if(i.Kind is "Uom" or "Warehouse"){if(i.Kind=="Uom"&&i.CompanyId!=Guid.Empty||i.Kind=="Warehouse"&&i.CompanyId==Guid.Empty)throw new InvalidOperationException("Invalid inventory catalog source scope.");Catalog(i.CompanyId,i.Id,i.Version,i.Timestamp,new(i.Version,i.Kind,i.SiteId,null,i.IsActive&&!i.IsDeleted),entry.Origin);}break;
    case ManufacturingCostRateChangedV1 r:
    {
     Audit(r.EventId,r.TenantId,r.Id,r.Version,r.Timestamp);
     if(r.CompanyId==Guid.Empty||r.TargetId==Guid.Empty||r.CurrencyId==Guid.Empty||r.TargetKind is not ("WorkCenter" or "ResourceGroup" or "Resource")||r.RateKind is not ("Labor" or "Machine" or "Overhead")||r.Status is not ("Draft" or "Approved" or "Archived")||r.AmountPerHour<0||r.AmountPerHour>999999999999999m||decimal.Round(r.AmountPerHour,4)!=r.AmountPerHour||r.EffectiveTo<=r.EffectiveFrom)throw new InvalidOperationException("Invalid canonical explicit manufacturing-rate source.");
     var key=("Rate",r.CompanyId,r.Id);rows.TryGetValue(key,out var old);if(Accept(old,r.Version,entry.Origin))Put(key,"Rate",r.Version,r.Timestamp,new CostingCanonicalRate(r.Version,"ManufacturingCostRate",r.TargetKind,r.TargetId,r.RateKind,r.CurrencyId,r.AmountPerHour,r.EffectiveFrom,r.EffectiveTo,r.Status,r.IsActive&&r.Status!="Archived"),entry.Origin);break;
    }
    case BomVersionReleasedV1 b:
     Release(entry,b.CompanyId,b.Id,b.Version,b.Timestamp,"Bom",x=>x with{PartId=b.PartId,SiteId=b.SiteId,EffectiveFrom=b.EffectiveFrom,EffectiveTo=b.EffectiveTo,SnapshotJson=b.SnapshotJson,IsActive=true});break;
    case RoutingVersionReleasedV1 r:
     Release(entry,r.CompanyId,r.Id,r.Version,r.Timestamp,"Routing",x=>x with{PartId=r.PartId,SiteId=r.SiteId,EffectiveFrom=r.EffectiveFrom,EffectiveTo=r.EffectiveTo,SnapshotJson=r.SnapshotJson,IsActive=true});break;
    case ManufacturingMethodReleasedV1 method:
    {
     Release(entry,method.CompanyId,method.Id,method.Version,method.Timestamp,"Method",x=>
     {
      var evidence=method.Evidence.Where(e=>e.Kind=="Uom"&&e.Id==method.OutputUomId).Take(10001).ToArray();var valid=evidence.Length is >0 and <=10000&&evidence.All(e=>e.ExpectedVersion>0&&e.ObservedVersion>=e.ExpectedVersion)&&evidence.Select(e=>e.ObservedVersion).Distinct().Take(2).Count()==1;
      return x with{PartId=method.PartId,SiteId=method.SiteId,PartSourceVersion=method.PartSourceVersion,EffectiveFrom=method.EffectiveFrom,EffectiveTo=method.EffectiveTo,SnapshotJson=method.BomSnapshotJson,RoutingSnapshotJson=method.RoutingSnapshotJson,BomVersionId=method.BomVersionId,BomSourceVersion=method.BomSourceVersion,RoutingVersionId=method.RoutingVersionId,RoutingSourceVersion=method.RoutingSourceVersion,OutputUomId=method.OutputUomId,OutputBaseQuantity=method.OutputBaseQuantity,OutputToPartBaseFactor=method.OutputToPartBaseFactor,MinimumQuantity=method.MinimumQuantity,MaximumQuantity=method.MaximumQuantity,OutputUomSourceVersion=valid?evidence[0].ObservedVersion:0,OutputUomRequiredVersion=valid?evidence.Max(x=>x.ExpectedVersion):0,IsActive=method.Version>x.EligibilityVersion};
     });break;
    }
    case ManufacturingMethodObsoletedV1 retired:
    {
     Audit(retired.EventId,retired.TenantId,retired.Id,retired.Version,retired.Timestamp);if(retired.CompanyId==Guid.Empty||retired.PartId==Guid.Empty)throw new InvalidOperationException("Invalid method retirement source identity.");
     var key=("Released",retired.CompanyId,retired.Id);rows.TryGetValue(key,out var old);var prior=old?.Fields as CostingCanonicalRelease??new();if(old!=null&&prior.Kind!="Method")throw new InvalidOperationException("Released source identity cannot move between owner facets.");
     var observed=Math.Max(prior.ReleaseVersion,prior.EligibilityVersion);if(retired.Version<observed||retired.Version==observed&&entry.Origin==ProjectionFactOrigin.PostFreezeDelta)break;
     if(entry.Origin!=ProjectionFactOrigin.PostFreezeDelta)CostingFrozenReleaseGuard.Validate(retired);
     var image=prior with{Kind="Method",PartId=retired.PartId,Version=Math.Max(prior.Version,retired.Version),EligibilityVersion=retired.Version,EligibilityTimestamp=retired.Timestamp.ToUniversalTime(),IsActive=false};
     Put(key,"Released",image.Version,EffectiveAudit(image),image,entry.Origin);break;
    }
   }
  }
  return ProjectionCanonicalEvidence.Summarize(dataset.Binding,rows.Values.Select(x=>new CanonicalProjectionRow(new(Owner,x.Kind,dataset.Binding.TenantId,x.Company,x.Id),x.Version,CostingCanonicalFields.StorageAudit(x.Timestamp),CostingCanonicalFields.Semantic(x.Fields))),ct);

  void Audit(Guid eventId,Guid tenant,Guid id,long version,DateTimeOffset timestamp)
  {if(eventId==Guid.Empty||tenant!=dataset.Binding.TenantId||id==Guid.Empty||version<1||timestamp==default)throw new InvalidOperationException("Publisher source identity/version/audit does not bind to the costing dataset.");}
  bool Accept(Image? old,long version,ProjectionFactOrigin origin)=>old==null||version>old.Version||version==old.Version&&origin!=ProjectionFactOrigin.PostFreezeDelta;
  void Put((string Table,Guid Company,Guid Id) key,string kind,long version,DateTimeOffset timestamp,object fields,ProjectionFactOrigin origin)
  {
   var image=new Image(kind,key.Company,key.Id,version,timestamp.ToUniversalTime(),fields,origin);
   if(rows.TryGetValue(key,out var old)&&old.Version==version&&old.Origin==origin&&origin!=ProjectionFactOrigin.PostFreezeDelta&&old.Fields is not CostingCanonicalRelease&&(CostingCanonicalFields.Semantic(old.Fields)!=CostingCanonicalFields.Semantic(fields)||old.Timestamp!=image.Timestamp))throw new InvalidOperationException("Conflicting same-phase equal-version sealed costing source identity.");
   rows[key]=image;
  }
  void Catalog(Guid company,Guid id,long version,DateTimeOffset timestamp,CostingCanonicalCatalog fields,ProjectionFactOrigin origin)
  {
   var key=("Catalog",company,id);rows.TryGetValue(key,out var old);if(old?.Fields is CostingCanonicalCatalog prior&&prior.Kind!=fields.Kind)throw new InvalidOperationException("Catalog source identity cannot move between typed facets.");if(Accept(old,version,origin))Put(key,"Catalog",version,timestamp,fields,origin);
  }
  void Release(Entry entry,Guid company,Guid id,long version,DateTimeOffset timestamp,string kind,Func<CostingCanonicalRelease,CostingCanonicalRelease> map)
  {
   var tenant=entry.Fact switch{BomVersionReleasedV1 b=>b.TenantId,RoutingVersionReleasedV1 r=>r.TenantId,ManufacturingMethodReleasedV1 m=>m.TenantId,_=>Guid.Empty};Audit(entry.Fact.EventId,tenant,id,version,timestamp);if(company==Guid.Empty)throw new InvalidOperationException("Released costing input must have a concrete company.");
   var key=("Released",company,id);rows.TryGetValue(key,out var old);var prior=old?.Fields as CostingCanonicalRelease??new();if(old!=null&&prior.Kind!=kind)throw new InvalidOperationException("Released source identity cannot move between typed owner facets.");
   var observed=kind=="Method"?prior.ReleaseVersion:prior.Version;
   if(version<observed||version==observed&&entry.Origin==ProjectionFactOrigin.PostFreezeDelta) return;
   if(entry.Origin!=ProjectionFactOrigin.PostFreezeDelta)CostingFrozenReleaseGuard.Validate(entry.Fact);
   var image=map(prior) with{Kind=kind,Version=Math.Max(prior.Version,version),ReleaseVersion=version,ReleaseTimestamp=timestamp.ToUniversalTime()};
   Put(key,"Released",image.Version,EffectiveAudit(image),image,entry.Origin);
  }
  async Task Read<T>(string alias)where T:class,IIntegrationEvent
  {
   var phase=ProjectionFactOrigin.AuthoritativeFrozen;long position=-1;
   await foreach(var entry in facts.ReadAsync<T>(dataset,ct).WithCancellation(ct))
   {
    ct.ThrowIfCancellationRequested();
    if(entry.Fact==null||!Enum.IsDefined(entry.Origin)||entry.Origin<phase||entry.SourceAlias!=alias||entry.Position<0||entry.Origin==phase&&entry.Position<=position||(entry.Origin==ProjectionFactOrigin.PostFreezeDelta?entry.SealId!=Guid.Empty||entry.Position<=dataset.FrozenHead||entry.Position>dataset.Binding.Head:entry.SealId==Guid.Empty)||!RebuildProofs.IsDigest(entry.PayloadDigest)||entry.PayloadDigest!=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))throw new InvalidOperationException("Unsealed, tampered, unordered or unbounded typed costing publisher evidence.");
    phase=entry.Origin;position=entry.Position;entries.Add(new(entry.Fact,entry.Origin,entry.Position,alias));
   }
  }
 }
 static DateTimeOffset EffectiveAudit(CostingCanonicalRelease image)=>image.EligibilityVersion>0&&image.EligibilityVersion>=image.ReleaseVersion?image.EligibilityTimestamp:image.ReleaseTimestamp;
}

/// <summary>ONLY own four projections, readonly trusted fixed-generation/all-company binding. No progress/verifier claims.</summary>
public sealed class CostingActualProjectionReader(IModuleStore<InventoryCostingModule> store,IProjectionExecutionContext execution):IOwnerActualProjectionReader
{
 public string Owner=>"Inventory.Costing";
 public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding,CancellationToken ct=default)
 {
  binding.Validate();ct.ThrowIfCancellationRequested();var current=execution.Current;
  if(binding.ConsumerOwner!=Owner||current==null||current.Owner!=Owner||!current.ReadOnly||!current.FixedGeneration||!current.AllCompanies||current.CompanyId!=Guid.Empty||current.GenerationId!=binding.GenerationId||current.TenantId!=binding.TenantId||current.OperationId!=binding.OperationId||current.ClaimNumber!=binding.ClaimNumber)throw new InvalidOperationException("Costing actual evidence requires the exact trusted readonly fixed-generation/all-company binding.");
  var rows=new List<CanonicalProjectionRow>();
  await Read<CostingPartReference>(r=>
  {
   if(r.CompanyId==Guid.Empty||r.BaseUomId==Guid.Empty)throw new InvalidOperationException("Invalid stored costing part scope/UOM.");
   return Row("Part",r,r.SourceTimestamp,new CostingCanonicalPart(r.Version,r.CostingIdentityVersion,r.ProductType,r.SerialTracking,r.LotTracking,r.RevisionControl,r.Number,r.Name,r.ItemType,r.SetupStatus,r.LifecycleStatus,r.BaseUomId,r.IsActive));
  });
  await Read<CostingCatalogReference>(r=>
  {
   if(r.Kind is not ("Company" or "Site" or "Currency" or "Uom" or "Warehouse")||r.Kind is "Company" or "Site" or "Warehouse"&&r.CompanyId==Guid.Empty||r.Kind is "Currency" or "Uom"&&r.CompanyId!=Guid.Empty||r.Kind=="Company"&&r.Id!=r.CompanyId)throw new InvalidOperationException("Invalid stored costing catalog facet/scope.");
   return Row("Catalog",r,r.SourceTimestamp,new CostingCanonicalCatalog(r.Version,r.Kind,r.ParentId,r.CurrencyId,r.IsActive));
  });
  await Read<CostingRateReference>(r=>Row("Rate",r,r.SourceTimestamp,new CostingCanonicalRate(r.Version,r.Kind,r.TargetKind,r.TargetId,r.RateKind,r.CurrencyId,r.AmountPerHour,r.EffectiveFrom,r.EffectiveTo,r.Status,r.IsActive)));
  await Read<ReleasedCostInput>(r=>
  {
   if(r.Kind is not ("Bom" or "Routing" or "Method")||r.CompanyId==Guid.Empty||r.PartId==Guid.Empty)throw new InvalidOperationException("Invalid stored released costing source facet/scope.");
   return Row("Released",r,r.SourceTimestamp,new CostingCanonicalRelease{Version=r.Version,ReleaseVersion=r.ReleaseVersion,EligibilityVersion=r.EligibilityVersion,ReleaseTimestamp=r.ReleaseTimestamp.ToUniversalTime(),EligibilityTimestamp=r.EligibilityTimestamp.ToUniversalTime(),PartId=r.PartId,SiteId=r.SiteId,CurrencyId=r.CurrencyId,BaseUomId=r.BaseUomId,EffectiveFrom=r.EffectiveFrom,EffectiveTo=r.EffectiveTo,ComponentsJson=r.ComponentsJson,Kind=r.Kind,SnapshotJson=r.SnapshotJson,RoutingSnapshotJson=r.RoutingSnapshotJson,PartSourceVersion=r.PartSourceVersion,BomVersionId=r.BomVersionId,BomSourceVersion=r.BomSourceVersion,RoutingVersionId=r.RoutingVersionId,RoutingSourceVersion=r.RoutingSourceVersion,OutputUomId=r.OutputUomId,OutputBaseQuantity=r.OutputBaseQuantity,OutputToPartBaseFactor=r.OutputToPartBaseFactor,OutputUomSourceVersion=r.OutputUomSourceVersion,OutputUomRequiredVersion=r.OutputUomRequiredVersion,MinimumQuantity=r.MinimumQuantity,MaximumQuantity=r.MaximumQuantity,IsActive=r.IsActive});
  });
  return ProjectionCanonicalEvidence.Summarize(binding,rows,ct);
  CanonicalProjectionRow Row(string kind,ProjectionEntity row,DateTimeOffset timestamp,object fields)=>new(new(Owner,kind,row.TenantId,row.CompanyId,row.Id),row.Version,CostingCanonicalFields.StorageAudit(timestamp),CostingCanonicalFields.Semantic(fields));
  async Task Read<T>(Func<T,CanonicalProjectionRow> map)where T:ProjectionEntity
  {
   Guid? company=null;Guid? id=null;
   while(true)
   {
    ct.ThrowIfCancellationRequested();var query=store.Query<T>().AsNoTracking().Where(x=>x.TenantId==binding.TenantId&&x.GenerationId==binding.GenerationId);
    if(company is {} lastCompany){var lastId=id!.Value;query=query.Where(x=>x.CompanyId.CompareTo(lastCompany)>0||x.CompanyId==lastCompany&&x.Id.CompareTo(lastId)>0);}
    var page=await query.OrderBy(x=>x.CompanyId).ThenBy(x=>x.Id).Take(100).ToListAsync(ct);foreach(var row in page){ct.ThrowIfCancellationRequested();rows.Add(map(row));}if(page.Count<100)break;company=page[^1].CompanyId;id=page[^1].Id;
   }
  }
 }
}

// Neutral semantic field records shared by the two independent mappings, never projection instances.
internal sealed record CostingCanonicalPart(long Version,long CostingIdentityVersion,string ProductType,string SerialTracking,string LotTracking,string RevisionControl,string Number,string Name,string ItemType,string SetupStatus,string LifecycleStatus,Guid BaseUomId,bool IsActive);
internal sealed record CostingCanonicalCatalog(long Version,string Kind,Guid? ParentId,Guid? CurrencyId,bool IsActive);
internal sealed record CostingCanonicalRate(long Version,string Kind,string TargetKind,Guid TargetId,string RateKind,Guid CurrencyId,decimal AmountPerHour,DateOnly EffectiveFrom,DateOnly? EffectiveTo,string Status,bool IsActive);
internal sealed record CostingCanonicalRelease
{
 public long Version{get;init;}public long ReleaseVersion{get;init;}public long EligibilityVersion{get;init;}
 public DateTimeOffset ReleaseTimestamp{get;init;}public DateTimeOffset EligibilityTimestamp{get;init;}
 public Guid PartId{get;init;}public Guid? SiteId{get;init;}public Guid CurrencyId{get;init;}public Guid BaseUomId{get;init;}
 public DateOnly EffectiveFrom{get;init;}public DateOnly? EffectiveTo{get;init;}public string ComponentsJson{get;init;}="[]";
 public string Kind{get;init;}="";public string SnapshotJson{get;init;}="";public string? RoutingSnapshotJson{get;init;}
 public long PartSourceVersion{get;init;}public Guid? BomVersionId{get;init;}public long BomSourceVersion{get;init;}public Guid? RoutingVersionId{get;init;}public long RoutingSourceVersion{get;init;}
 public Guid OutputUomId{get;init;}public decimal OutputBaseQuantity{get;init;}public decimal OutputToPartBaseFactor{get;init;}public long OutputUomSourceVersion{get;init;}public long OutputUomRequiredVersion{get;init;}
 public decimal MinimumQuantity{get;init;}public decimal? MaximumQuantity{get;init;}public bool IsActive{get;init;}=true;
}
internal static class CostingCanonicalFields
{
 internal static string Semantic(object fields)=>fields is CostingCanonicalRelease released?Canonical(new{released.Version,released.ReleaseVersion,released.EligibilityVersion,ReleaseTimestamp=StorageAudit(released.ReleaseTimestamp),EligibilityTimestamp=StorageAudit(released.EligibilityTimestamp),released.PartId,released.SiteId,released.CurrencyId,released.BaseUomId,released.EffectiveFrom,released.EffectiveTo,Components=Document(released.ComponentsJson),released.Kind,Snapshot=Document(released.SnapshotJson),RoutingSnapshot=Document(released.RoutingSnapshotJson),released.PartSourceVersion,released.BomVersionId,released.BomSourceVersion,released.RoutingVersionId,released.RoutingSourceVersion,released.OutputUomId,released.OutputBaseQuantity,released.OutputToPartBaseFactor,released.OutputUomSourceVersion,released.OutputUomRequiredVersion,released.MinimumQuantity,released.MaximumQuantity,released.IsActive}):ProjectionCanonicalEvidence.StableJson(JsonSerializer.SerializeToElement(fields,fields.GetType(),JsonOptions));
 static readonly JsonSerializerOptions JsonOptions=new(){Converters={new CanonicalDecimalConverter()}};
 static string Canonical<T>(T fields)=>ProjectionCanonicalEvidence.StableJson(JsonSerializer.SerializeToElement(fields,JsonOptions));
 // Lossless decimal-value normalization, not economics recalculation. Provider scale is not source semantics.
 sealed class CanonicalDecimalConverter:System.Text.Json.Serialization.JsonConverter<decimal>
 {
  public override decimal Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)=>reader.GetDecimal();
  public override void Write(Utf8JsonWriter writer,decimal value,JsonSerializerOptions options)=>writer.WriteRawValue(value.ToString("G29",System.Globalization.CultureInfo.InvariantCulture));
 }
 // Facet audit columns share the root DateTimeOffset binary-storage resolution (100 microseconds).
 // This never changes immutable executable JSON or the exact sealed publisher payload/hash.
 internal static DateTimeOffset StorageAudit(DateTimeOffset value){var ticks=value.UtcTicks;return new DateTimeOffset(ticks-ticks%1000,TimeSpan.Zero);}
 static JsonElement Document(string? json)
 {
  if(string.IsNullOrWhiteSpace(json))return JsonSerializer.SerializeToElement(json);
  using var document=JsonDocument.Parse(json);return document.RootElement.Clone();
 }
}
