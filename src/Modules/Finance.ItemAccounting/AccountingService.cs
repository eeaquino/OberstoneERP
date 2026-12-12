using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class AccountingService(IModuleStore<FinanceItemAccountingModule> store,IProjectionExecutionContext? execution=null)
{
 public IQueryable<T> Scoped<T>(Guid tenant,Guid company) where T:SetupEntity
 {
  var query=store.Query<T>().Where(x=>x.TenantId==tenant && x.CompanyId==company);
  if(typeof(ProjectionEntity).IsAssignableFrom(typeof(T)) && execution?.Current is { } current)
   query=query.Where(x=>EF.Property<Guid>(x,nameof(ProjectionEntity.GenerationId))==current.GenerationId);
  return execution?.Current?.ReadOnly==true?query.AsNoTracking():query;
 }
 public async Task<AccountingResolution> ResolveAsync(ResolutionContext context,IReadOnlyList<RoleMapping>? draft,CancellationToken ct)
 {
  var part=await Scoped<PartProjection>(context.TenantId,context.CompanyId).SingleOrDefaultAsync(x=>x.Id==context.PartId,ct);
  var groups=new List<GroupProjection>();var seen=new HashSet<Guid>();var id=part?.GroupId;
  while(id.HasValue && seen.Add(id.Value)) { var g=await Scoped<GroupProjection>(context.TenantId,context.CompanyId).SingleOrDefaultAsync(x=>x.Id==id,ct);if(g is null)break;groups.Add(g);id=g.ParentId;if(groups.Count>128)throw new ApiException(422,"HierarchyTooDeep","Group hierarchy exceeds 128 levels."); }
  var targets=groups.Select(x=>x.Id).Append(context.PartId).Append(context.CompanyId).ToList();if(part?.FamilyId is Guid family)targets.Add(family);if(context.WarehouseId is Guid warehouse)targets.Add(warehouse);
  var assignments=await Scoped<AccountingAssignment>(context.TenantId,context.CompanyId).Where(x=>targets.Contains(x.TargetId) && x.EffectiveFrom<=context.EffectiveDate && (x.EffectiveTo==null || context.EffectiveDate<x.EffectiveTo)).ToListAsync(ct);
  var pgids=assignments.Where(x=>x.PostingGroupId.HasValue).Select(x=>x.PostingGroupId!.Value).Distinct().ToArray();
  var pg=await Scoped<PostingGroup>(context.TenantId,context.CompanyId).Where(x=>pgids.Contains(x.Id)).ToListAsync(ct);
  assignments.AddRange(await Scoped<AccountingAssignment>(context.TenantId,context.CompanyId).Where(x=>pgids.Contains(x.TargetId) && x.TargetKind==AssignmentTarget.PostingGroup && x.EffectiveFrom<=context.EffectiveDate && (x.EffectiveTo==null || context.EffectiveDate<x.EffectiveTo)).ToListAsync(ct));
  var pids=assignments.Where(x=>x.ProfileId.HasValue).Select(x=>x.ProfileId!.Value).ToArray();
  var profiles=await Scoped<PostingProfile>(context.TenantId,context.CompanyId).Where(x=>pids.Contains(x.Id)).ToListAsync(ct);
  var mappings=profiles.SelectMany(x=>AccountingResolver.Decode<RoleMapping>(x.MappingsJson)).Concat(assignments.SelectMany(x=>AccountingResolver.Decode<RoleMapping>(x.OverridesJson))).Concat(draft??[]).ToArray();
  var aids=mappings.Where(x=>x.AccountId.HasValue).Select(x=>x.AccountId!.Value).Distinct().ToArray();
  var accounts=await Scoped<AccountProjection>(context.TenantId,context.CompanyId).Where(x=>aids.Contains(x.Id)).ToListAsync(ct);
  var costing=await Scoped<CostingProjection>(context.TenantId,context.CompanyId).Where(x=>x.PartId==context.PartId && x.IsActive && x.EffectiveFrom<=context.EffectiveDate && (x.EffectiveTo==null || context.EffectiveDate<x.EffectiveTo) && (x.SiteId==null || x.SiteId==context.SiteId) && (x.WarehouseId==null || x.WarehouseId==context.WarehouseId)).OrderByDescending(x=>x.WarehouseId.HasValue).ThenByDescending(x=>x.SiteId.HasValue).ToListAsync(ct);
  if(part?.IsStocked!=true)costing.Clear();
  var company=await Scoped<ScopeProjection>(context.TenantId,context.CompanyId).SingleOrDefaultAsync(x=>x.Id==context.CompanyId && x.Kind=="Company",ct);
  var baseCurrency=company?.CurrencyId is Guid baseId?await Scoped<CurrencyProjection>(context.TenantId,Guid.Empty).SingleOrDefaultAsync(x=>x.TenantId==context.TenantId && x.CompanyId==Guid.Empty && x.Id==baseId,ct):null;
  var policy=costing.FirstOrDefault();var transactionCurrencyId=part?.IsStocked==true?policy?.CurrencyId:company?.CurrencyId;
  var transactionCurrency=transactionCurrencyId is Guid currencyId?await Scoped<CurrencyProjection>(context.TenantId,Guid.Empty).SingleOrDefaultAsync(x=>x.TenantId==context.TenantId && x.CompanyId==Guid.Empty && x.Id==currencyId,ct):null;
  var additional=new List<PostingRole>();
  if(part?.IsStocked==true && policy?.Method=="StandardCosting") {if(part?.IsPurchasable==true)additional.Add(PostingRole.PurchasePriceVariance);if(part?.IsManufactured==true)additional.Add(PostingRole.ManufacturingVariance);}
  var dimensionIds=mappings.SelectMany(x=>new[]{x.CostCenterId,x.ProfitCenterId}).Where(x=>x.HasValue).Select(x=>x!.Value).Distinct().ToArray();
  var dimensions=await LoadDimensionsAsync(context.TenantId,context.CompanyId,dimensionIds,ct);
  var result=AccountingResolver.Resolve(context,part,groups,assignments,profiles,pg,accounts,draft,additional,dimensions);
  var errors=result.Issues.ToList();
  if(baseCurrency is null || !baseCurrency.IsActive || company?.CurrencyId is null)errors.Add(new("company.currencyId","ReferenceNotReady","Authoritative company base currency and active tenant currency snapshot are required."));
  if(part?.IsStocked==true && policy is null)errors.Add(new("costingPolicy","ReferenceNotReady","Costing method evidence is required to determine all mandatory posting roles."));
  if(policy is not null && (policy.Status!="Approved" || !new[]{"StandardCosting","AverageCosting","MovingAverageCosting","FIFO","LIFO","SpecificIdentification"}.Contains(policy.Method)))errors.Add(new("costingPolicy","ReferenceNotReady","Approved supported costing-method evidence is required."));
  if(policy is not null && !await Scoped<CurrencyProjection>(context.TenantId,Guid.Empty).AnyAsync(x=>x.TenantId==context.TenantId && x.CompanyId==Guid.Empty && x.Id==policy.CurrencyId && x.IsActive,ct))errors.Add(new("costingPolicy.currencyId","ReferenceNotReady","Current tenant currency evidence is unknown or inactive."));
  if(policy is not null && part is not null && policy.PartSourceVersion!=part.Version)errors.Add(new("costingPolicy","ReferenceNotReady","Costing policy evidence targets a different part source version; revalidate with its owner."));
  if(policy is not null && costing.Count(x=>x.SiteId==policy.SiteId && x.WarehouseId==policy.WarehouseId)>1)errors.Add(new("costingPolicy","AmbiguousCostingPolicy","Multiple equally specific costing policies."));
  if(!await Scoped<ScopeProjection>(context.TenantId,context.CompanyId).AnyAsync(x=>x.Id==context.CompanyId && x.Kind=="Company" && x.IsActive,ct))errors.Add(new("companyId","ReferenceNotReady","Company scope evidence is unknown or inactive."));
  if(part?.FamilyId is Guid familyId && !await Scoped<ScopeProjection>(context.TenantId,context.CompanyId).AnyAsync(x=>x.Id==familyId && x.Kind=="ProductFamily" && x.IsActive,ct))errors.Add(new("productFamilyId","ReferenceNotReady","Family classification evidence is unknown or inactive."));
  if(context.SiteId.HasValue && !await Scoped<ScopeProjection>(context.TenantId,context.CompanyId).AnyAsync(x=>x.Id==context.SiteId && x.Kind=="Site" && x.IsActive,ct))errors.Add(new("siteId","ReferenceNotReady","Site is unknown or inactive."));
  if(context.WarehouseId.HasValue && !await Scoped<ScopeProjection>(context.TenantId,context.CompanyId).AnyAsync(x=>x.Id==context.WarehouseId && x.Kind=="Warehouse" && x.IsActive && x.ParentId==context.SiteId,ct))errors.Add(new("warehouseId","ReferenceNotReady","Warehouse/site evidence is unknown, inactive or incompatible."));
  var roleResults=result.Roles.Select(role=>
  {
   var account=accounts.SingleOrDefault(x=>x.Id==role.AccountId);
   return account?.CurrencyId is not null && account.CurrencyId!=transactionCurrencyId
    ? role with {Issues=role.Issues.Append(new ValidationIssue(role.Role.ToString(),"AccountCurrencyIncompatible","Currency-specific account lacks matching observed costing-currency policy.")).ToArray()}
    : role;
  }).ToArray();
  return result with {Roles=roleResults,IsReady=result.IsReady && errors.Count==0 && roleResults.All(x=>x.Issues.Count==0),Issues=errors,ItemType=part?.ItemType,ProductType=part?.ProductType,PartReference=new(part is null?"Unknown":"Observed",part?.Version??0,part?.ObservedAt),CompanyReference=new(company is null?"Unknown":!company.IsActive?"Inactive":"Observed",company?.Version??0,company?.ObservedAt),BaseCurrencyId=company?.CurrencyId,BaseCurrencyReference=new(baseCurrency is null?"Unknown":!baseCurrency.IsActive?"Inactive":"Observed",baseCurrency?.Version??0,baseCurrency?.ObservedAt),TransactionCurrencyId=transactionCurrencyId,TransactionCurrencyReference=new(transactionCurrency is null?"Unknown":!transactionCurrency.IsActive?"Inactive":"Observed",transactionCurrency?.Version??0,transactionCurrency?.ObservedAt)};
 }
 public async Task InvalidateAsync(Guid tenant,Guid company,CancellationToken ct)
 {
  if(execution?.Current?.ReadOnly==true)throw new InvalidOperationException("Projection export scopes are read-only.");
  if(execution?.Current?.IsStandby==true)return;
  // Re-evaluate observed evidence in the same transaction. Never edit historical snapshots.
  var all=await Scoped<ResolutionSnapshot>(tenant,company).ToListAsync(ct);
  var parts=await Scoped<PartProjection>(tenant,company).Select(x=>x.Id).ToListAsync(ct);
  var contexts=all.GroupBy(x=>new{x.PartId,x.SiteId,x.WarehouseId,x.EffectiveDate}).Select(g=>g.OrderByDescending(x=>x.Version).First()).Select(x=>new ResolutionContext(tenant,company,x.PartId,x.SiteId,x.WarehouseId,x.EffectiveDate)).ToList();
  var today=DateOnly.FromDateTime(DateTime.UtcNow);
  foreach(var partId in parts) if(!contexts.Any(x=>x.PartId==partId && x.SiteId==null && x.WarehouseId==null && x.EffectiveDate==today))contexts.Add(new(tenant,company,partId,null,null,today));
  var versions=all.GroupBy(x=>x.PartId).ToDictionary(x=>x.Key,x=>x.Max(s=>s.Version));
  // Default-company evidence last: consumers must still filter context, not treat site evidence as company-global.
  foreach(var context in contexts.OrderByDescending(x=>x.SiteId.HasValue || x.WarehouseId.HasValue))
  {
   var result=await ResolveAsync(context,null,ct);var version=versions.GetValueOrDefault(context.PartId)+1;versions[context.PartId]=version;
   var snapshot=new ResolutionSnapshot{Id=Guid.CreateVersion7(),TenantId=tenant,CompanyId=company,Version=version,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow,PartId=context.PartId,PartSourceVersion=result.PartSourceVersion,SiteId=context.SiteId,WarehouseId=context.WarehouseId,EffectiveDate=context.EffectiveDate,IsReady=result.IsReady,ResultJson=JsonSerializer.Serialize(result)};
   store.Add(snapshot);await store.PublishAsync(new PartAccountingReadinessChangedV1{EventId=Guid.CreateVersion7(),TenantId=tenant,CompanyId=company,Id=context.PartId,Version=version,PartSourceVersion=result.PartSourceVersion,PartTypeSourceVersion=result.PartSourceVersion,ItemType=result.ItemType,ProductType=result.ProductType,CompanySourceVersion=result.CompanyReference?.SourceVersion??0,BaseCurrencyId=result.BaseCurrencyId,BaseCurrencySourceVersion=result.BaseCurrencyReference?.SourceVersion??0,RequiredRoles=result.RequiredRoles.Select(x=>x.ToString()).ToArray(),IsReady=result.IsReady,IssueCodes=result.Issues.Concat(result.Roles.SelectMany(x=>x.Issues)).Select(x=>x.Code).Distinct().ToArray(),EffectiveDate=context.EffectiveDate,SiteId=context.SiteId,WarehouseId=context.WarehouseId},ct);
  }
 }
 public async Task<ResolutionSnapshot> CaptureAsync(IRequestScope scope,ResolutionContext context,CancellationToken ct)
 {
  if(execution?.Current is { } current && (current.ReadOnly || current.IsStandby))throw new InvalidOperationException("Projection replay/export cannot capture business readiness history.");
  var result=await ResolveAsync(context,null,ct);var snapshot=new ResolutionSnapshot();Api.NewEntity(snapshot,scope);snapshot.PartId=context.PartId;snapshot.PartSourceVersion=result.PartSourceVersion;snapshot.EffectiveDate=context.EffectiveDate;snapshot.SiteId=context.SiteId;snapshot.WarehouseId=context.WarehouseId;snapshot.IsReady=result.IsReady;snapshot.ResultJson=JsonSerializer.Serialize(result);
  // Advance per-part evidence version, regardless of context; snapshots are append-only historical records.
  snapshot.Version=1+(await Scoped<ResolutionSnapshot>(scope.TenantId,scope.CompanyId).Where(x=>x.PartId==context.PartId).Select(x=>(long?)x.Version).MaxAsync(ct)??0);
  store.Add(snapshot);await store.PublishAsync(new PartAccountingReadinessChangedV1{EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=context.PartId,Version=snapshot.Version,PartSourceVersion=result.PartSourceVersion,PartTypeSourceVersion=result.PartSourceVersion,ItemType=result.ItemType,ProductType=result.ProductType,CompanySourceVersion=result.CompanyReference?.SourceVersion??0,BaseCurrencyId=result.BaseCurrencyId,BaseCurrencySourceVersion=result.BaseCurrencyReference?.SourceVersion??0,RequiredRoles=result.RequiredRoles.Select(x=>x.ToString()).ToArray(),IsReady=result.IsReady,IssueCodes=result.Issues.Concat(result.Roles.SelectMany(x=>x.Issues)).Select(x=>x.Code).Distinct().ToArray(),EffectiveDate=context.EffectiveDate,SiteId=context.SiteId,WarehouseId=context.WarehouseId},ct);await store.SaveChangesAsync(ct);return snapshot;
 }
 public async Task<IReadOnlyList<DimensionProjection>> LoadDimensionsAsync(Guid tenant,Guid company,IEnumerable<Guid> ids,CancellationToken ct)
 {
  var result=new List<DimensionProjection>();var seen=new HashSet<Guid>();var frontier=ids.Distinct().ToArray();
  for(var depth=0;frontier.Length>0;depth++)
  {
   if(depth>=128)throw new ApiException(422,"HierarchyTooDeep","Dimension hierarchy exceeds supported depth.");
   var current=frontier.Where(x=>seen.Add(x)).ToArray();if(current.Length==0)break;
   var rows=await Scoped<DimensionProjection>(tenant,company).Where(x=>current.Contains(x.Id)).ToListAsync(ct);result.AddRange(rows);frontier=rows.Where(x=>x.ParentId.HasValue).Select(x=>x.ParentId!.Value).Where(x=>!seen.Contains(x)).Distinct().ToArray();
  }
  return result;
 }
 public async Task GuardAssignmentScopeAsync(IRequestScope scope,AssignmentTarget kind,Guid target,Guid? site,CancellationToken ct)
 {
  var siteKey=site??Guid.Empty;var guard=await Scoped<AssignmentScopeGuard>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.TargetKind==kind && x.TargetId==target && x.SiteKey==siteKey,ct);
  if(guard is null){guard=new(){TargetKind=kind,TargetId=target,SiteKey=siteKey};Api.NewEntity(guard,scope);store.Add(guard);}else Api.Changed(guard,scope);
 }
 public async Task ValidateMappingsAsync(IRequestScope scope,IReadOnlyList<RoleMapping> mappings,CancellationToken ct,bool releasing=false,DateOnly? effectiveDate=null)
 {
  if(mappings.Count>Enum.GetValues<PostingRole>().Length || mappings.Select(x=>x.Role).Distinct().Count()!=mappings.Count)throw new ApiException(422,"DuplicateRole","Roles must be unique.");
  foreach(var m in mappings)
  {
   if(!Enum.IsDefined(m.Role) || !Enum.IsDefined(m.Mode))throw new ApiException(422,"InvalidMapping","Unknown role or mode.");
   if(m.Mode!=MappingMode.Override && (m.AccountId.HasValue || m.RequiredAccountVersion!=0 || m.CostCenterId.HasValue || m.ProfitCenterId.HasValue || m.RequiredCostCenterVersion!=0 || m.RequiredProfitCenterVersion!=0))throw new ApiException(422,"InvalidMapping","Inherit and NotApplicable cannot carry account/dimension values.");
   if(m.Mode!=MappingMode.Override)continue;
   var a=await Scoped<AccountProjection>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==m.AccountId,ct);
   if(a is null || m.RequiredAccountVersion<=0 || a.Version<m.RequiredAccountVersion)throw new ApiException(422,"ReferenceNotReady","Account evidence has not reached the required selected version.");
   if(!a.IsActive || !a.IsPostingAllowed || !AccountingResolver.Decode<string>(a.AllowedRolesJson).Contains(m.Role.ToString()))throw new ApiException(422,"AccountNotEligible","Account is not eligible for this role.");
   if((!m.CostCenterId.HasValue && m.RequiredCostCenterVersion!=0) || (!m.ProfitCenterId.HasValue && m.RequiredProfitCenterVersion!=0))throw new ApiException(422,"InvalidMapping","Dimension source versions require selected IDs.");
   var dimensions=await LoadDimensionsAsync(scope.TenantId,scope.CompanyId,new[]{m.CostCenterId,m.ProfitCenterId}.Where(x=>x.HasValue).Select(x=>x!.Value),ct);
   var context=new ResolutionContext(scope.TenantId,scope.CompanyId,Guid.Empty,null,null,effectiveDate??DateOnly.FromDateTime(DateTime.UtcNow));
   foreach(var d in new[]{(Id:m.CostCenterId,Kind:"CostCenter",Version:m.RequiredCostCenterVersion),(Id:m.ProfitCenterId,Kind:"ProfitCenter",Version:m.RequiredProfitCenterVersion)})
    if(d.Id.HasValue){var issue=AccountingResolver.DimensionIssue(context,d.Id.Value,d.Kind,d.Version,dimensions);if(issue is not null)throw new ApiException(422,issue.Code,issue.Message,issue.Field);}
   if(releasing && ((a.RequiresCostCenter && !m.CostCenterId.HasValue) || (a.RequiresProfitCenter && !m.ProfitCenterId.HasValue)))throw new ApiException(422,"RequiredDimensionMissing","Released profile must establish required dimension policy.");
  }
 }
}
