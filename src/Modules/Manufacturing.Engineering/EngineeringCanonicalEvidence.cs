using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;

/// <summary>Independent typed publisher-fact recipes. Never reads a store, handler, receipt, method, or existing projection.</summary>
public sealed class EngineeringExpectedProjectionBuilder(IFrozenProjectionFactReader facts):IOwnerExpectedProjectionBuilder
{
 public string Owner=>"Manufacturing.Engineering";
 public IReadOnlyList<ProjectionSourceContract> SourceContracts=>Sources;
 public static IReadOnlyList<ProjectionSourceContract> Sources {get;}=Array.AsReadOnly(new[]{
  new ProjectionSourceContract("Inventory.Items",typeof(PartChangedV1).FullName!,"Part"),
  new ProjectionSourceContract("Inventory.Items",typeof(RevisionReferenceChangedV1).FullName!,"Revision"),
  new ProjectionSourceContract("Manufacturing.BillOfMaterials",typeof(BomVersionReleasedV1).FullName!,"BomRelease"),
  new ProjectionSourceContract("Manufacturing.BillOfMaterials",typeof(BomVersionChangedV1).FullName!,"BomEligibility"),
  new ProjectionSourceContract("Manufacturing.Routing",typeof(RoutingVersionReleasedV1).FullName!,"RoutingRelease"),
  new ProjectionSourceContract("Manufacturing.Routing",typeof(RoutingVersionChangedV1).FullName!,"RoutingEligibility"),
  new ProjectionSourceContract("Manufacturing.Common",typeof(ManufacturingReferenceChangedV1).FullName!,"Manufacturing"),
  new ProjectionSourceContract("Finance.Common",typeof(ScopeReferenceChangedV1).FullName!,"Scope"),
  new ProjectionSourceContract("Finance.Common",typeof(BootstrapReferenceChangedV1).FullName!,"Bootstrap"),
  new ProjectionSourceContract("Inventory.Common",typeof(InventoryReferenceChangedV1).FullName!,"Inventory"),
  new ProjectionSourceContract("Purchasing.Common",typeof(SupplierReferenceChangedV1).FullName!,"Supplier"),
  new ProjectionSourceContract("Purchasing.Common",typeof(SupplierServiceReferenceChangedV1).FullName!,"SupplierService")});
 public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset,CancellationToken ct=default)
 {
  dataset.Validate();ct.ThrowIfCancellationRequested();
  if(dataset.Binding.ConsumerOwner!=Owner||!dataset.Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal)))throw new InvalidOperationException("Engineering expected construction requires its exact closed twelve-contract source manifest.");
  var inputs=new List<Input>();
  await Read<PartChangedV1>("Part",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Part",m.IsActive));
  await Read<RevisionReferenceChangedV1>("Revision",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Revision",m.IsActive&&m.Status!="Obsolete"));
  await Read<BomVersionReleasedV1>("BomRelease",m=>{if(string.IsNullOrWhiteSpace(m.SnapshotJson)||m.SourceVersions is null)throw new InvalidOperationException("Missing original BOM executable source/pins.");return Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Bom",true,Facet.Release);});
  await Read<BomVersionChangedV1>("BomEligibility",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Bom",m.IsActive&&(m.Status is "Active" or "Released"),Facet.Eligibility));
  await Read<RoutingVersionReleasedV1>("RoutingRelease",m=>{if(string.IsNullOrWhiteSpace(m.SnapshotJson)||m.SourceEvidence is null)throw new InvalidOperationException("Missing original Routing executable source/pins.");return Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Routing",true,Facet.Release);});
  await Read<RoutingVersionChangedV1>("RoutingEligibility",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Routing",m.IsActive&&m.IsReleased,Facet.Eligibility));
  await Read<ManufacturingReferenceChangedV1>("Manufacturing",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted));
  await Read<ScopeReferenceChangedV1>("Scope",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted));
  await Read<BootstrapReferenceChangedV1>("Bootstrap",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted));
  await Read<InventoryReferenceChangedV1>("Inventory",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,m.Kind,m.IsActive&&!m.IsDeleted));
  await Read<SupplierReferenceChangedV1>("Supplier",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"Supplier",m.IsActive&&!m.IsDeleted&&m.Status=="Approved"));
  await Read<SupplierServiceReferenceChangedV1>("SupplierService",m=>Map(m,m.TenantId,m.CompanyId,m.Id,m.Version,m.Timestamp,"SupplierService",m.IsActive&&!m.IsDeleted&&m.Status=="Approved"));
  var rows=new Dictionary<(Guid Company,Guid Id),State>();
  foreach(var input in inputs.OrderBy(x=>x.Origin).ThenBy(x=>x.Position).ThenBy(x=>x.Alias,StringComparer.Ordinal))
  {
   ct.ThrowIfCancellationRequested();var key=(input.Company,input.Id);
   if(!rows.TryGetValue(key,out var state)){state=new(input.Kind);rows.Add(key,state);}else if(state.Kind!=input.Kind)throw new InvalidOperationException("Publisher identity cannot move between Engineering projection kinds.");
   state.Apply(input);
  }
  return ProjectionCanonicalEvidence.Summarize(dataset.Binding,rows.Select(x=>x.Value.Row(Owner,dataset.Binding.TenantId,x.Key.Company,x.Key.Id)),ct);

  Input Map<T>(T message,Guid tenant,Guid company,Guid id,long version,DateTimeOffset timestamp,string kind,bool active,Facet facet=Facet.Ordinary)where T:class,IIntegrationEvent
  {
   if(message.EventId==Guid.Empty||tenant!=dataset.Binding.TenantId||id==Guid.Empty||version<=0||timestamp==default||string.IsNullOrWhiteSpace(kind)||company==Guid.Empty&&kind is not("Uom" or "Conversion" or "Currency" or "Tenant"))throw new InvalidOperationException("Invalid Engineering canonical publisher identity/scope/version/audit.");
   return new(company,id,version,timestamp,kind,active,facet,JsonSerializer.Serialize(message),default,0,"");
  }
  async Task Read<T>(string alias,Func<T,Input> map)where T:class,IIntegrationEvent
  {
   var phase=ProjectionFactOrigin.AuthoritativeFrozen;long position=-1;
   await foreach(var entry in facts.ReadAsync<T>(dataset,ct).WithCancellation(ct))
   {
    ct.ThrowIfCancellationRequested();
    if(entry.Fact is null||entry.Fact.GetType()!=typeof(T)||!Enum.IsDefined(entry.Origin)||entry.Origin<phase||entry.SourceAlias!=alias||entry.Position<0||entry.Origin==phase&&entry.Position<=position||
      (entry.Origin==ProjectionFactOrigin.PostFreezeDelta?entry.SealId!=Guid.Empty||entry.Position<=dataset.FrozenHead||entry.Position>dataset.Binding.Head:entry.SealId==Guid.Empty)||!RebuildProofs.IsDigest(entry.PayloadDigest)||entry.PayloadDigest!=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))throw new InvalidOperationException("Unsealed, unordered, unbounded or hash-conflicting Engineering publisher evidence.");
    phase=entry.Origin;position=entry.Position;inputs.Add(map(entry.Fact)with{Origin=entry.Origin,Position=entry.Position,Alias=entry.SourceAlias});
   }
  }
 }
 private enum Facet {Ordinary,Release,Eligibility}
 private sealed record Input(Guid Company,Guid Id,long Version,DateTimeOffset Timestamp,string Kind,bool Active,Facet Facet,string Json,ProjectionFactOrigin Origin,long Position,string Alias);
 private sealed class State(string kind)
 {
  public string Kind {get;}=kind;long source,release,eligibility;bool active;Input? ordinaryFact,releaseFact,eligibilityFact;
  public void Apply(Input next)
  {
   var prior=next.Facet switch{Facet.Release=>releaseFact,Facet.Eligibility=>eligibilityFact,_=>ordinaryFact};
   var clock=next.Facet switch{Facet.Release=>release,Facet.Eligibility=>eligibility,_=>source};if(next.Version<clock)return;
   var sealedFact=next.Origin is ProjectionFactOrigin.AuthoritativeFrozen or ProjectionFactOrigin.DerivedFrozen;
   if(next.Version==clock&&prior is not null)
   {
    var same=prior.Json==next.Json&&prior.Timestamp.ToUniversalTime()==next.Timestamp.ToUniversalTime();
    if(sealedFact)
    {
     if(!same&&next.Origin<=prior.Origin)throw new InvalidOperationException("Conflicting equal-clock Engineering sealed source facets.");
     if(next.Origin<prior.Origin)return;
    }
    else
    {
     // Established defensive tombstone precedence is not generic equal-clock correction authority.
     if(next.Facet!=Facet.Release&&next.Active&&!active)return;
     if(!(next.Facet!=Facet.Release&&!next.Active&&active))
     {if(!same)throw new InvalidOperationException("Conflicting same-active equal-clock unsealed Engineering source evidence.");return;}
    }
   }
   if(next.Facet==Facet.Release)
   {
    release=next.Version;releaseFact=next;
    if(next.Version>source){source=next.Version;active=true;}
    else if(sealedFact&&next.Version==source&&eligibility<next.Version)active=true;
   }
   else if(next.Facet==Facet.Eligibility)
   {
    eligibility=next.Version;eligibilityFact=next;
    if(next.Version>source||sealedFact&&next.Version==source){source=next.Version;active=next.Active;}
    else if(next.Version==source&&!next.Active&&active)active=false;
   }
   else {source=next.Version;active=next.Active;ordinaryFact=next;}
  }
  public CanonicalProjectionRow Row(string owner,Guid tenant,Guid company,Guid id)
  {
   var snapshot=Kind is "Bom" or "Routing"?releaseFact?.Json??"{}":ordinaryFact?.Json??"{}";
   var status=eligibilityFact?.Json??"{}";
   var audit=Kind is "Bom" or "Routing"?(eligibility>=release&&eligibilityFact is not null?eligibilityFact:releaseFact):ordinaryFact;
   if(audit is null)throw new InvalidOperationException("Canonical Engineering row lacks genuine selected publisher audit.");
   return EngineeringCanonicalRows.Row(owner,tenant,company,id,Kind,source,active,release,eligibility,snapshot,status,audit.Timestamp);
  }
 }
}

/// <summary>Own foreign rows only, under ROOT's fixed-generation readonly scope. No method/readiness/operation/receipt reads or progress guesses.</summary>
public sealed class EngineeringActualProjectionReader(IModuleStore<EngineeringModule> store,IProjectionExecutionContext execution):IOwnerActualProjectionReader
{
 public string Owner=>"Manufacturing.Engineering";
 public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding,CancellationToken ct=default)
 {
  binding.Validate();ct.ThrowIfCancellationRequested();var scope=execution.Current;
  if(binding.ConsumerOwner!=Owner||scope is null||scope.Owner!=Owner||!scope.ReadOnly||!scope.FixedGeneration||!scope.AllCompanies||scope.CompanyId!=Guid.Empty||scope.TenantId!=binding.TenantId||scope.GenerationId!=binding.GenerationId||scope.OperationId!=binding.OperationId||scope.ClaimNumber!=binding.ClaimNumber)throw new InvalidOperationException("Engineering actual canonical reads require the exact trusted readonly fixed-generation/all-company binding.");
  var result=new List<CanonicalProjectionRow>();Guid? company=null;Guid? id=null;
  while(true)
  {
   ct.ThrowIfCancellationRequested();var query=store.Query<EngineeringReference>().AsNoTracking().Where(x=>x.TenantId==binding.TenantId&&x.GenerationId==binding.GenerationId);
   if(company is {} afterCompany){var afterId=id!.Value;query=query.Where(x=>x.CompanyId.CompareTo(afterCompany)>0||x.CompanyId==afterCompany&&x.Id.CompareTo(afterId)>0);}
   var page=await query.OrderBy(x=>x.CompanyId).ThenBy(x=>x.Id).Take(100).ToArrayAsync(ct);
   foreach(var row in page)
   {
    ct.ThrowIfCancellationRequested();var auditJson=row.Kind is "Bom" or "Routing"?(row.EligibilitySourceVersion>=row.ReleaseSnapshotSourceVersion&&row.EligibilitySourceVersion>0?row.EligibilitySnapshotJson:row.SnapshotJson):row.SnapshotJson;
    var timestamp=EngineeringCanonicalRows.SourceAudit(auditJson,row.TenantId,row.CompanyId,row.Id);
    result.Add(EngineeringCanonicalRows.Row(Owner,row.TenantId,row.CompanyId,row.Id,row.Kind,row.SourceVersion,row.IsActive,row.ReleaseSnapshotSourceVersion,row.EligibilitySourceVersion,row.SnapshotJson,row.EligibilitySnapshotJson,timestamp));
   }
   if(page.Length<100)break;company=page[^1].CompanyId;id=page[^1].Id;
  }
  return ProjectionCanonicalEvidence.Summarize(binding,result,ct);
 }
}
internal static class EngineeringCanonicalRows
{
 internal static CanonicalProjectionRow Row(string owner,Guid tenant,Guid company,Guid id,string kind,long source,bool active,long release,long eligibility,string snapshot,string status,DateTimeOffset timestamp)
 {
  // Raw immutable envelope strings retain typed publisher audit, exact source pins, dates, status, code/name and quote economics.
  return new(new(owner,"EngineeringReference:"+kind,tenant,company,id),source,timestamp,ProjectionCanonicalEvidence.StableJson(new{Kind=kind,IsActive=active,ReleaseSnapshotSourceVersion=release,EligibilitySourceVersion=eligibility,SnapshotJson=snapshot,EligibilitySnapshotJson=status}));
 }
 internal static DateTimeOffset SourceAudit(string json,Guid tenant,Guid company,Guid id)
 {
  using var document=JsonDocument.Parse(json);var root=document.RootElement;
  if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("Timestamp",out var audit)||!audit.TryGetDateTimeOffset(out var timestamp)||timestamp==default||!root.TryGetProperty("EventId",out var eventId)||!eventId.TryGetGuid(out var eventGuid)||eventGuid==Guid.Empty||!root.TryGetProperty("TenantId",out var scopeTenant)||scopeTenant.GetGuid()!=tenant||!root.TryGetProperty("CompanyId",out var scopeCompany)||scopeCompany.GetGuid()!=company||!root.TryGetProperty("Id",out var sourceId)||sourceId.GetGuid()!=id)throw new InvalidOperationException("Stored Engineering foreign row lacks genuine publisher identity/audit; local ObservedAt is not source evidence.");
  return timestamp;
 }
}
