using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.ItemAccounting;

/// <summary>
/// Second-wave readiness is recomputed from new-generation foreign evidence and current owned GL definitions.
/// Historical readiness payloads are never restored: only the genuine owner's sequence/audit/applicability
/// metadata authorizes the fact version and context. Missing source sequences fail closed.
/// </summary>
public sealed class ItemAccountingFrozenDerivedReferenceExporter(
 IModuleStore<FinanceItemAccountingModule> store,AccountingService accounting,IProjectionExecutionContext execution):IFrozenDerivedReferenceExporter
{
 public string Owner=>"Finance.ItemAccounting";
 public IReadOnlyCollection<Type> ContractTypes{get;}=Array.AsReadOnly(new[]{typeof(PartAccountingReadinessChangedV1)});
 // ResolveAsync reads these foreign projections; owned GL definitions and sequence metadata are not dependencies.
 // Account/dimension eligibility must include their derived correction, while costing uses policy, not cost readiness.
 public IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies{get;}=Array.AsReadOnly(new[]
 {
  new FrozenProjectionReadDependency("Inventory.Items",typeof(OberstoneERP.Modules.Inventory.Items.Contracts.PartChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Inventory.Items",typeof(OberstoneERP.Modules.Inventory.Items.Contracts.ItemGroupChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Inventory.Items",typeof(OberstoneERP.Modules.Inventory.Items.Contracts.ProductFamilyChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Inventory.Common",typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Inventory.Costing",typeof(OberstoneERP.Modules.Inventory.Costing.Contracts.CostingPolicyChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen),
  new FrozenProjectionReadDependency("Finance.ChartOfAccounts",typeof(OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts.AccountReferenceChangedV1).FullName!,ProjectionImportKind.DerivedReconciliation),
  new FrozenProjectionReadDependency("Finance.Controlling",typeof(OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1).FullName!,ProjectionImportKind.DerivedReconciliation)
 });
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken cancellationToken)
 {
  ArgumentNullException.ThrowIfNull(request);ArgumentNullException.ThrowIfNull(writer);var scope=execution.Current;
  if(request.Owner!=Owner || request.OperationId==Guid.Empty || request.ExportId==Guid.Empty || request.TenantId==Guid.Empty || request.GenerationId==Guid.Empty || request.ClaimNumber<=0 || request.ChunkSize is <1 or >100 ||
   scope is null || scope.Owner!=Owner || scope.TenantId!=request.TenantId || scope.CompanyId!=Guid.Empty || !scope.AllCompanies || scope.Kind!=ProjectionExecutionKind.DerivedExportReconciliation || !scope.ReadOnly || !scope.FixedGeneration ||
   scope.OperationId!=request.OperationId || scope.GenerationId!=request.GenerationId || scope.ClaimNumber!=request.ClaimNumber)
   throw Unknown("A matching trusted tenant-wide read-only derived export scope and chunk size 1..100 are required.");
  // Include owned subjects whose rebuilt foreign part is absent, so deletion/unknown evidence cannot hide them.
  // This projection never selects historical IsReady, ResultJson or foreign-source-version payload fields.
  var subjects=store.Query<ResolutionSnapshot>().AsNoTracking().Where(x=>x.TenantId==request.TenantId).Select(x=>new {x.CompanyId,x.PartId})
   .Union(store.Query<PartProjection>().AsNoTracking().Where(x=>x.TenantId==request.TenantId && x.GenerationId==request.GenerationId).Select(x=>new {x.CompanyId,PartId=x.Id}));
  Subject? after=null;
  while(true)
  {
   cancellationToken.ThrowIfCancellationRequested();var query=subjects;
   if(after is { } cursor)query=query.Where(x=>x.CompanyId.CompareTo(cursor.CompanyId)>0 || (x.CompanyId==cursor.CompanyId && x.PartId.CompareTo(cursor.PartId)>0));
   var page=await query.OrderBy(x=>x.CompanyId).ThenBy(x=>x.PartId).Take(request.ChunkSize).ToArrayAsync(cancellationToken);
   foreach(var subject in page)
   {
    cancellationToken.ThrowIfCancellationRequested();
    var source=await store.Query<ResolutionSnapshot>().AsNoTracking().Where(x=>x.TenantId==request.TenantId && x.CompanyId==subject.CompanyId && x.PartId==subject.PartId)
     .OrderByDescending(x=>x.Version).Select(x=>new Sequence(x.Version,x.CreatedAt,x.ModifiedAt,x.EffectiveDate,x.SiteId,x.WarehouseId)).FirstOrDefaultAsync(cancellationToken);
    if(subject.CompanyId==Guid.Empty || subject.PartId==Guid.Empty || source is null || source.Version<=0 || source.EffectiveDate==default || source.SiteId==Guid.Empty || source.WarehouseId==Guid.Empty)
     throw Unknown("A genuine positive owner readiness sequence and captured applicability are required; no sequence is fabricated for new subjects.");
    var stamp=source.ModifiedAt==default?source.CreatedAt:source.ModifiedAt;
    if(stamp==default || stamp.Offset!=TimeSpan.Zero || (source.CreatedAt!=default && source.CreatedAt.Offset!=TimeSpan.Zero))throw Unknown("Genuine owner readiness audit must be present and UTC.");
    var context=new ResolutionContext(request.TenantId,subject.CompanyId,subject.PartId,source.SiteId,source.WarehouseId,source.EffectiveDate);
    var result=await accounting.ResolveAsync(context,null,cancellationToken);
    var fact=new PartAccountingReadinessChangedV1
    {
     EventId=Guid.Empty,Timestamp=stamp,TenantId=request.TenantId,CompanyId=subject.CompanyId,Id=subject.PartId,Version=source.Version,
     PartSourceVersion=result.PartSourceVersion,PartTypeSourceVersion=result.PartSourceVersion,ItemType=result.ItemType,ProductType=result.ProductType,
     CompanySourceVersion=result.CompanyReference?.SourceVersion??0,BaseCurrencyId=result.BaseCurrencyId,BaseCurrencySourceVersion=result.BaseCurrencyReference?.SourceVersion??0,
     RequiredRoles=result.RequiredRoles.Select(x=>x.ToString()).ToArray(),IsReady=result.IsReady,
     IssueCodes=result.Issues.Concat(result.Roles.SelectMany(x=>x.Issues)).Select(x=>x.Code).Distinct().ToArray(),EffectiveDate=source.EffectiveDate,SiteId=source.SiteId,WarehouseId=source.WarehouseId
    };
    await writer.WriteAsync(fact,$"PartAccountingReadiness/{subject.CompanyId:N}/{subject.PartId:N}",source.Version,cancellationToken);
   }
   if(page.Length<request.ChunkSize)return;after=new(page[^1].CompanyId,page[^1].PartId);
  }
 }
 sealed record Subject(Guid CompanyId,Guid PartId);
 sealed record Sequence(long Version,DateTimeOffset CreatedAt,DateTimeOffset ModifiedAt,DateOnly EffectiveDate,Guid? SiteId,Guid? WarehouseId);
 static InvalidOperationException Unknown(string message)=>new("FrozenSourceUnknown: "+message);
}
