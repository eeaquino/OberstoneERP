using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;

/// <summary>Own persisted original method facts only; no mutable draft reconstruction or release execution.</summary>
public sealed class EngineeringFrozenReferenceExporter(IModuleStore<EngineeringModule> store):IFrozenReferenceExporter
{
 public string Owner=>"Manufacturing.Engineering";
 public IReadOnlyCollection<Type> ContractTypes {get;}=[typeof(ManufacturingMethodReleasedV1),typeof(ManufacturingMethodObsoletedV1)];
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken ct)
 {
  ValidateRequest(request,Owner);ArgumentNullException.ThrowIfNull(writer);Guid? cursor=null;
  while(true)
  {
   var query=store.Query<ManufacturingMethodVersion>().AsNoTracking().Where(x=>x.TenantId==request.TenantId);
   if(cursor is {} after)query=query.Where(x=>x.Id.CompareTo(after)>0);
   var page=await query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToArrayAsync(ct);
   foreach(var row in page)
   {
    if(row.Id==Guid.Empty||row.CompanyId==Guid.Empty||row.Version<=0)throw Unknown("Invalid method source identity/version.");
    if(row.ReleaseSnapshotJson is {} json)
    {
     var fact=JsonSerializer.Deserialize<ManufacturingMethodReleasedV1>(json)??throw Unknown("Missing saved method release.");
     if(fact.TenantId!=row.TenantId||fact.CompanyId!=row.CompanyId||fact.Id!=row.Id||fact.MethodId!=row.MethodId||fact.PartId!=row.PartId||fact.RevisionId!=row.RevisionId||fact.Version<=0||fact.Version>row.Version||fact.EventId==Guid.Empty||fact.Timestamp==default||fact.BomVersionId==Guid.Empty||fact.BomSourceVersion<=0||fact.PartSourceVersion<=0||fact.OutputUomId==Guid.Empty||fact.OutputBaseQuantity<=0||fact.OutputToPartBaseFactor<=0||string.IsNullOrWhiteSpace(fact.BomSnapshotJson)||fact.Evidence is null||fact.Evidence.Length==0||fact.RoutingVersionId.HasValue&&(fact.RoutingSourceVersion<=0||string.IsNullOrWhiteSpace(fact.RoutingSnapshotJson)))throw Unknown("Invalid original method release ownership, source pins or executable payload.");
     await writer.WriteAsync(fact,$"method/{row.Id:D}/release",fact.Version,ct);
    }
    else if(row.Status is "Released" or "Obsolete")throw Unknown("Released method lacks its original persisted release snapshot/version.");
    if(row.Status=="Obsolete")
    {
     if(string.IsNullOrWhiteSpace(row.ObsoleteEventJson))throw Unknown("Obsolete method lacks original persisted retirement envelope.");
     var fact=JsonSerializer.Deserialize<ManufacturingMethodObsoletedV1>(row.ObsoleteEventJson)??throw Unknown("Missing original retirement.");
     if(fact.TenantId!=row.TenantId||fact.CompanyId!=row.CompanyId||fact.Id!=row.Id||fact.PartId!=row.PartId||fact.RevisionId!=row.RevisionId||fact.Version<=0||fact.Version>row.Version||fact.EventId==Guid.Empty||fact.Timestamp==default||string.IsNullOrWhiteSpace(fact.Reason))throw Unknown("Invalid original method retirement.");
     await writer.WriteAsync(fact,$"method/{row.Id:D}/retirement",fact.Version,ct);
    }
   }
   if(page.Length<request.ChunkSize)return;cursor=page[^1].Id;
  }
 }
 internal static void ValidateRequest(FrozenExportRequest request,string owner)
 {
  if(request.Owner!=owner||request.OperationId==Guid.Empty||request.ExportId==Guid.Empty||request.TenantId==Guid.Empty||request.GenerationId==Guid.Empty||request.ClaimNumber<=0||request.ChunkSize is <1 or >100)throw Unknown("Invalid bounded Engineering export request.");
 }
 internal static InvalidOperationException Unknown(string reason)=>new("FrozenSourceUnknown: "+reason);
}

/// <summary>Explicit new-epoch derived export: pure validation, never readiness publication/bootstrap/Advance.</summary>
public sealed class EngineeringFrozenDerivedReferenceExporter(IModuleStore<EngineeringModule> store,IProjectionExecutionContext projectionContext):IFrozenDerivedReferenceExporter
{
 public string Owner=>"Manufacturing.Engineering";
 public IReadOnlyCollection<Type> ContractTypes {get;}=[typeof(MethodReadinessChangedV1)];
 // Validate consumes authoritative lifecycle/revision, original release+eligibility facets, catalogs and quote masters.
 // It does not require derived Part/Method readiness; own method masters are not foreign projection dependencies.
 public IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies {get;}=Array.AsReadOnly(
  EngineeringExpectedProjectionBuilder.Sources.Select(x=>new FrozenProjectionReadDependency(x.Publisher,x.ContractName,ProjectionImportKind.AuthoritativeFrozen)).ToArray());
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken ct)
 {
  EngineeringFrozenReferenceExporter.ValidateRequest(request,Owner);ArgumentNullException.ThrowIfNull(writer);
  var scope=projectionContext.Current;
  if(scope is null||scope.Kind!=ProjectionExecutionKind.DerivedExportReconciliation||!scope.ReadOnly||scope.TenantId!=request.TenantId||scope.GenerationId!=request.GenerationId||scope.OperationId!=request.OperationId||scope.ClaimNumber!=request.ClaimNumber||!scope.AllCompanies||scope.Owner!=Owner)throw new InvalidOperationException("Derived readiness export requires the trusted new-epoch read-only owner scope.");
  Guid? cursor=null;
  while(true)
  {
   var query=store.Query<ManufacturingMethodVersion>().AsNoTracking().Where(x=>x.TenantId==request.TenantId);
   if(cursor is {} after)query=query.Where(x=>x.Id.CompareTo(after)>0);
   var page=await query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToArrayAsync(ct);
   foreach(var row in page)
   {
    if(row.Id==Guid.Empty||row.CompanyId==Guid.Empty||row.ModifiedBy==Guid.Empty||row.Version<=0||row.CreatedAt==default&&row.ModifiedAt==default)throw EngineeringFrozenReferenceExporter.Unknown("Missing canonical method identity/audit version.");
    var service=new EngineeringSetupService(store,new EngineeringActorContext(row.TenantId,row.CompanyId,row.ModifiedBy,"FrozenDerivedRead"),projectionContext);
    var (validation,evidence)=service.Validate(row);
    await writer.WriteAsync(new MethodReadinessChangedV1{Timestamp=row.ModifiedAt!=default?row.ModifiedAt:row.CreatedAt,TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,PartId=row.PartId,RevisionId=row.RevisionId,SiteId=row.SiteId,PartSourceVersion=evidence.FirstOrDefault(x=>x.Kind=="Part")?.ObservedVersion??0,RevisionSourceVersion=evidence.FirstOrDefault(x=>x.Kind=="Revision")?.ObservedVersion??0,IsReady=validation.IsReady&&row.Status=="Released",IssueCodes=validation.Issues.Select(x=>x.Code).Distinct().ToArray(),Evidence=evidence},$"method/{row.Id:D}/readiness",row.Version,ct);
   }
   if(page.Length<request.ChunkSize)return;cursor=page[^1].Id;
  }
 }
}
