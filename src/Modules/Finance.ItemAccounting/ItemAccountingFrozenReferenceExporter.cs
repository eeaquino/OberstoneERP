using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.ItemAccounting;

/// <summary>
/// Captures only genuinely owned persisted definitions in the existing publisher ABI.
/// Inactive/unreleased definitions remain facts; foreign eligibility is not authoritative source data.
/// The coordinator supplies the held source snapshot, trusted tenant-wide scope and event identities.
/// Readiness belongs to the separate second-wave exporter; historical cache payloads are never authority.
/// </summary>
public sealed class ItemAccountingFrozenReferenceExporter(
 IModuleStore<FinanceItemAccountingModule> store,IProjectionExecutionContext execution):IFrozenReferenceExporter
{
 public string Owner=>"Finance.ItemAccounting";
 public IReadOnlyCollection<Type> ContractTypes{get;}=Array.AsReadOnly(new[]{typeof(PostingGroupChangedV1),typeof(PostingProfileChangedV1),typeof(AccountingAssignmentChangedV1),typeof(AdjustmentPostingPolicyChangedV1)});
 public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken cancellationToken)
 {
  ArgumentNullException.ThrowIfNull(request);ArgumentNullException.ThrowIfNull(writer);
  var scope=execution.Current;
  if(request.Owner!=Owner || request.OperationId==Guid.Empty || request.ExportId==Guid.Empty || request.TenantId==Guid.Empty || request.GenerationId==Guid.Empty || request.ClaimNumber<=0 || request.ChunkSize is <1 or >100 ||
   scope is null || scope.Owner!=Owner || scope.TenantId!=request.TenantId || scope.CompanyId!=Guid.Empty || !scope.AllCompanies || scope.Kind!=ProjectionExecutionKind.FrozenExport || !scope.ReadOnly ||
   scope.OperationId!=request.OperationId || scope.GenerationId!=request.GenerationId || scope.ClaimNumber!=request.ClaimNumber)
   throw Unknown("A matching trusted tenant-wide frozen export scope and chunk size 1..100 are required.");
  await Page<PostingGroup>(request,writer,cancellationToken);
  await Page<PostingProfile>(request,writer,cancellationToken);
  await Page<AccountingAssignment>(request,writer,cancellationToken);
  await Page<AdjustmentPostingPolicy>(request,writer,cancellationToken);
 }
 async Task Page<T>(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken ct)where T:SetupEntity
 {
  Guid? after=null;
  while(true)
  {
   ct.ThrowIfCancellationRequested();var query=store.Query<T>().IgnoreQueryFilters().AsNoTracking().Where(x=>x.TenantId==request.TenantId);
   if(after is Guid cursor)query=query.Where(x=>x.Id.CompareTo(cursor)>0);
   var page=await query.OrderBy(x=>x.Id).Take(request.ChunkSize).ToArrayAsync(ct);
   foreach(var row in page)
   {
    ct.ThrowIfCancellationRequested();var fact=Fact(row,request.TenantId);
    await writer.WriteAsync(fact,$"{typeof(T).Name}/{row.CompanyId:N}/{row.Id:N}",row.Version,ct);
   }
   if(page.Length<request.ChunkSize)return;after=page[^1].Id;
  }
 }
 static IIntegrationEvent Fact(SetupEntity row,Guid tenant)
 {
  var stamp=row.ModifiedAt==default?row.CreatedAt:row.ModifiedAt;
  if(row.TenantId!=tenant || row.CompanyId==Guid.Empty || row.Id==Guid.Empty || row.Version<=0 || stamp==default || stamp.Offset!=TimeSpan.Zero ||
   (row.CreatedAt!=default && row.CreatedAt.Offset!=TimeSpan.Zero))throw Unknown("Persisted identity, company, positive source version and UTC audit are required.");
  return row switch
  {
   PostingGroup x when !string.IsNullOrWhiteSpace(x.Code) && !string.IsNullOrWhiteSpace(x.Name)=>new PostingGroupChangedV1(Guid.Empty,stamp,x.TenantId,x.CompanyId,x.Id,x.Version,x.Code,x.Name,x.IsActive),
   PostingProfile x when !string.IsNullOrWhiteSpace(x.Code) && !string.IsNullOrWhiteSpace(x.Name) && x.FamilyId!=Guid.Empty && x.Revision>0=>new PostingProfileChangedV1(Guid.Empty,stamp,x.TenantId,x.CompanyId,x.Id,x.Version,x.IsReleased,x.IsActive),
   AccountingAssignment x when Enum.IsDefined(x.TargetKind) && x.TargetId!=Guid.Empty && x.SiteId!=Guid.Empty && x.EffectiveFrom!=default && (!x.EffectiveTo.HasValue || x.EffectiveTo>x.EffectiveFrom)=>new AccountingAssignmentChangedV1(Guid.Empty,stamp,x.TenantId,x.CompanyId,x.Id,x.Version,x.TargetKind.ToString(),x.TargetId,x.IsActive),
   AdjustmentPostingPolicy x when !string.IsNullOrWhiteSpace(x.Code) && !string.IsNullOrWhiteSpace(x.Name) && x.FamilyId!=Guid.Empty && x.Revision>0 && x.AdjustmentTypeId!=Guid.Empty && x.RequiredTypeVersion>0 && x.SiteId!=Guid.Empty && x.CurrencyId!=Guid.Empty && x.EffectiveFrom!=default && (!x.EffectiveTo.HasValue || x.EffectiveTo>x.EffectiveFrom)=>new AdjustmentPostingPolicyChangedV1
   {
    EventId=Guid.Empty,Timestamp=stamp,TenantId=x.TenantId,CompanyId=x.CompanyId,Id=x.Id,Version=x.Version,AdjustmentTypeId=x.AdjustmentTypeId,RequiredTypeVersion=x.RequiredTypeVersion,
    CurrencyId=x.CurrencyId,RequiredCurrencyVersion=x.RequiredCurrencyVersion,FamilyId=x.FamilyId,Revision=x.Revision,SiteId=x.SiteId,EffectiveFrom=x.EffectiveFrom,EffectiveTo=x.EffectiveTo,IsActive=x.IsActive,IsReleased=x.IsReleased
   },
   _=>throw Unknown("Persisted source definition is invalid or outside the closed publisher manifest.")
  };
 }
 static InvalidOperationException Unknown(string message)=>new("FrozenSourceUnknown: "+message);
}
