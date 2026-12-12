using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class TransactionPreviewService
{
 readonly AccountingService accounting;
 public TransactionPreviewService(IModuleStore<FinanceItemAccountingModule> store,AccountingService accounting)
 {
  ArgumentNullException.ThrowIfNull(store);
  this.accounting=accounting;
 }
 static RoleResolution Role(AccountingResolution r,PostingRole role)=>r.Roles.SingleOrDefault(x=>x.Role==role)??new(role,null,null,null,[],[new(role.ToString(),"PreviewAccountMissing","Required transaction role has no resolved account.")],null,IsRequired:true);
 static IEnumerable<ValidationIssue> RoleIssues(RoleResolution role)=>role.Issues.Concat(role.AccountId.HasValue?[]:new[]{new ValidationIssue(role.Role.ToString(),"PreviewAccountMissing","Required transaction role has no resolved account.")});
 async Task<Guid?> CurrencyAsync(ResolutionContext context,CancellationToken ct)
 {
  if(!await accounting.Scoped<PartProjection>(context.TenantId,context.CompanyId).AnyAsync(x=>x.Id==context.PartId && x.IsStocked,ct))return await accounting.Scoped<ScopeProjection>(context.TenantId,context.CompanyId).Where(x=>x.Id==context.CompanyId && x.Kind=="Company" && x.IsActive).Select(x=>x.CurrencyId).SingleOrDefaultAsync(ct);
  return await accounting.Scoped<CostingProjection>(context.TenantId,context.CompanyId).Where(x=>x.PartId==context.PartId && x.IsActive && x.Status=="Approved" && x.EffectiveFrom<=context.EffectiveDate && (x.EffectiveTo==null || context.EffectiveDate<x.EffectiveTo) && (x.SiteId==null || x.SiteId==context.SiteId) && (x.WarehouseId==null || x.WarehouseId==context.WarehouseId)).OrderByDescending(x=>x.WarehouseId.HasValue).ThenByDescending(x=>x.SiteId.HasValue).Select(x=>(Guid?)x.CurrencyId).FirstOrDefaultAsync(ct);
 }
 public async Task<TransactionPreviewResult> PreviewAsync(IRequestScope scope,ResolutionRequest r,CancellationToken ct)
 {
  if(r.EffectiveDate==default || r.PartId==Guid.Empty)throw new ApiException(422,"PreviewContextRequired","Part and explicit business date required.");
  if(r.DraftOverrides.Select(x=>x.Role).Distinct().Count()!=r.DraftOverrides.Length)throw new ApiException(422,"DuplicateRole","Draft roles must be unique.");
  if(r.TransactionOverride is not null){Api.RequirePermission(scope,"finance.itemaccounting.transaction-override");if(r.TransactionKind!="Adjustment")throw new ApiException(422,"InvalidTransactionOverride","Transaction overrides in this slice are permitted only for adjustment offsets.");}
  if(r.TransactionKind=="Transfer")return await TransferAsync(scope,r,ct);
  var context=new ResolutionContext(scope.TenantId,scope.CompanyId,r.PartId,r.SiteId,r.WarehouseId,r.EffectiveDate);
  var draft=r.TransactionKind=="Adjustment"?r.DraftOverrides.Where(x=>x.Role is not (PostingRole.InventoryAdjustmentGain or PostingRole.InventoryAdjustmentLoss)).ToArray():r.DraftOverrides;
  var result=await accounting.ResolveAsync(context,draft,ct);var issues=result.Issues.ToList();var currency=await CurrencyAsync(context,ct);
  if(r.CurrencyId.HasValue && r.CurrencyId!=currency)issues.Add(new("currencyId","TransactionCurrencyIncompatible","Requested currency differs from applicable observed costing currency."));
  if(r.TransactionKind=="Adjustment")
  {
   if(!r.AdjustmentTypeId.HasValue || r.Value==0)throw new ApiException(422,"AdjustmentContextRequired","Adjustment type, its selected source version and nonzero signed total value required.");
   if(r.AdjustmentOrigin is not ("Manual" or "CycleCount" or "PhysicalInventory"))throw new ApiException(422,"InvalidAdjustmentOrigin","AdjustmentOrigin must be Manual, CycleCount or PhysicalInventory.");
   var type=await accounting.Scoped<AdjustmentTypeProjection>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==r.AdjustmentTypeId,ct);
   var policies=await accounting.Scoped<AdjustmentPostingPolicy>(scope.TenantId,scope.CompanyId).Where(x=>x.AdjustmentTypeId==r.AdjustmentTypeId && x.IsActive && x.IsReleased && x.EffectiveFrom<=r.EffectiveDate && (x.EffectiveTo==null || r.EffectiveDate<x.EffectiveTo) && (x.SiteId==null || x.SiteId==r.SiteId)).ToListAsync(ct);
   var maps=policies.SelectMany(x=>AccountingResolver.Decode<RoleMapping>(x.MappingsJson)).Concat(r.TransactionOverride is null?[]:new[]{r.TransactionOverride}).ToArray();
   var ids=maps.Where(x=>x.AccountId.HasValue).Select(x=>x.AccountId!.Value).Distinct().ToArray();var accounts=await accounting.Scoped<AccountProjection>(scope.TenantId,scope.CompanyId).Where(x=>ids.Contains(x.Id)).ToListAsync(ct);
   var dims=await accounting.LoadDimensionsAsync(scope.TenantId,scope.CompanyId,maps.SelectMany(x=>new[]{x.CostCenterId,x.ProfitCenterId}).Where(x=>x.HasValue).Select(x=>x!.Value),ct);
   // An invalid explicitly authorized override is a semantic error, never a type-policy or generic fallback.
   if(r.TransactionOverride is not null)
   {
    var expected=r.Value>0?PostingRole.InventoryAdjustmentGain:PostingRole.InventoryAdjustmentLoss;
    if(r.TransactionOverride.Role!=expected)throw new ApiException(422,"InvalidTransactionOverride","Override role does not match signed adjustment direction.");
    var validation=TransactionResolver.Explicit(context,r.TransactionOverride,accounts,dims,new("TransactionOverride",r.PartId,0,null,null,MappingMode.Override),currency);
    if(!validation.IsEligible){var failure=validation.Issues.First();throw new ApiException(422,failure.Code,failure.Message,failure.Field);}
   }
   var currencyIds=policies.Where(x=>x.CurrencyId.HasValue).Select(x=>x.CurrencyId!.Value).Distinct().ToArray();var currencies=await accounting.Scoped<CurrencyProjection>(scope.TenantId,Guid.Empty).Where(x=>x.TenantId==scope.TenantId && x.CompanyId==Guid.Empty && currencyIds.Contains(x.Id)).ToListAsync(ct);
   var offset=TransactionResolver.Adjustment(context,type,r.RequiredAdjustmentTypeVersion,r.Value,policies,r.TransactionOverride,accounts,dims,currency,currencies);
   var allowed=type is not null && (r.AdjustmentOrigin switch{"Manual"=>type.AllowManualAdjustment,"CycleCount"=>type.AllowCycleCount,"PhysicalInventory"=>type.AllowPhysicalInventory,_=>false});
   if(type is not null && !allowed)issues.Add(new("adjustmentOrigin","AdjustmentTypeNotEligible","Type does not allow requested adjustment origin."));
   if(type?.RequiresApproval==true)issues.Add(new("approval","ApprovalRequiredForExecution","Account preview does not approve the adjustment or authorize journal execution.","Warning"));
   if(type?.RequiresReason==true && string.IsNullOrWhiteSpace(r.AdjustmentReason))issues.Add(new("adjustmentReason","ReasonRequiredForExecution","The executing owner requires an adjustment reason.","Warning"));
   var inventory=Role(result,PostingRole.InventoryAsset);issues.AddRange(RoleIssues(inventory));issues.AddRange(RoleIssues(offset));
   // Do not show generic part adjustment mappings as transaction candidates.
   var baseRoles=result.Roles.Where(x=>x.Role is not (PostingRole.InventoryAdjustmentGain or PostingRole.InventoryAdjustmentLoss)).ToArray();
   result=result with{Roles=baseRoles,IsReady=result.Issues.Count==0 && baseRoles.All(x=>x.Issues.Count==0)};
   return new(!issues.Any(x=>x.Severity=="Error"),"Adjustment",result,null,null,offset,null,TransactionResolver.AdjustmentLines(r.Value,inventory,offset,context),issues);
  }
  (PostingRole Debit,PostingRole Credit)? pair=r.TransactionKind switch{"Receipt"=>(PostingRole.InventoryAsset,PostingRole.PurchaseAccrual),"Shipment"=>(PostingRole.CostOfGoodsSold,PostingRole.InventoryAsset),"ProductionIssue"=>(PostingRole.WIP,PostingRole.InventoryAsset),"Completion"=>(PostingRole.InventoryAsset,PostingRole.WIP),_=>null};
  var lines=new List<PreviewLine>();if(r.TransactionKind is not null && pair is null)issues.Add(new("transactionKind","UnsupportedTransactionKind","No posting illustration exists for this transaction kind."));
  if(pair.HasValue)foreach(var side in new[]{("Debit",pair.Value.Debit),("Credit",pair.Value.Credit)}){var role=Role(result,side.Item2);issues.AddRange(RoleIssues(role));lines.Add(new(side.Item1,role.Role,role.AccountId,Math.Abs(r.Value),r.TransactionKind,context.SiteId,context.WarehouseId,role.Trace,role.Reference,role.IsEligible));}
  return new(result.IsReady && !issues.Any(x=>x.Severity=="Error"),r.TransactionKind??"Resolution",result,null,null,null,null,lines,issues);
 }
 async Task<RoleResolution> TransitAsync(IRequestScope scope,Guid partId,DateOnly date,Guid? currency,CancellationToken ct)
 {
  RoleResolution Block(string code,string message)=>new(PostingRole.InventoryInTransit,null,null,null,[],[new("transit",code,message)],null,IsRequired:true);
  var candidates=await accounting.Scoped<AccountingAssignment>(scope.TenantId,scope.CompanyId).Where(x=>x.TargetKind==AssignmentTarget.Company && x.TargetId==scope.CompanyId && x.SiteId==null && x.IsActive && x.EffectiveFrom<=date && (x.EffectiveTo==null || date<x.EffectiveTo)).ToListAsync(ct);
  if(candidates.Count!=1)return Block(candidates.Count>1?"AmbiguousAssignment":"TransitMappingMissing","Exactly one effective company-default transit assignment is required.");
  var assignment=candidates[0];var profile=await accounting.Scoped<PostingProfile>(scope.TenantId,scope.CompanyId).SingleOrDefaultAsync(x=>x.Id==assignment.ProfileId,ct);
  if(profile is null || !profile.IsReleased || !profile.IsActive || assignment.ProfileVersion<=0 || profile.Version<assignment.ProfileVersion)return Block("TransitReleaseProvenanceMissing","Company transit mapping must pin an observed active released profile version.");
  var overrides=AccountingResolver.Decode<RoleMapping>(assignment.OverridesJson).Where(x=>x.Role==PostingRole.InventoryInTransit).ToArray();if(overrides.Length>1)return Block("InvalidMapping","Duplicate transit role overrides.");
  var mapping=overrides.SingleOrDefault();if(mapping is null || mapping.Mode==MappingMode.Inherit){var maps=AccountingResolver.Decode<RoleMapping>(profile.MappingsJson).Where(x=>x.Role==PostingRole.InventoryInTransit).ToArray();if(maps.Length!=1)return Block("TransitMappingMissing","Released company profile must explicitly define one transit role.");mapping=maps[0];}
  var accounts=await accounting.Scoped<AccountProjection>(scope.TenantId,scope.CompanyId).Where(x=>x.Id==mapping.AccountId).ToListAsync(ct);var dimensions=await accounting.LoadDimensionsAsync(scope.TenantId,scope.CompanyId,new[]{mapping.CostCenterId,mapping.ProfitCenterId}.Where(x=>x.HasValue).Select(x=>x!.Value),ct);
  return TransactionResolver.Explicit(new(scope.TenantId,scope.CompanyId,partId,null,null,date),mapping,accounts,dimensions,new("Company",scope.CompanyId,assignment.Version,profile.Id,profile.Version,mapping.Mode,profile.Name),currency);
 }
 async Task<TransactionPreviewResult> TransferAsync(IRequestScope scope,ResolutionRequest r,CancellationToken ct)
 {
  if(!r.SourceSiteId.HasValue || !r.DestinationSiteId.HasValue || !r.SourceWarehouseId.HasValue || !r.DestinationWarehouseId.HasValue || r.SourceWarehouseId==r.DestinationWarehouseId || r.Value<=0 || r.Quantity<=0)throw new ApiException(422,"TransferContextRequired","Distinct source/destination warehouses, both sites and positive total value/quantity required.");
  if(r.DraftOverrides.Length>0)throw new ApiException(422,"TransferDraftAmbiguous","Transfer previews resolve independently persisted source/destination mappings; single-context draft overrides are ambiguous.");
  var sourceContext=new ResolutionContext(scope.TenantId,scope.CompanyId,r.PartId,r.SourceSiteId,r.SourceWarehouseId,r.EffectiveDate);var destContext=new ResolutionContext(scope.TenantId,scope.CompanyId,r.PartId,r.DestinationSiteId,r.DestinationWarehouseId,r.EffectiveDate);
  var source=await accounting.ResolveAsync(sourceContext,null,ct);var destination=await accounting.ResolveAsync(destContext,null,ct);var issues=source.Issues.Select(x=>x with{Field="source."+x.Field}).Concat(destination.Issues.Select(x=>x with{Field="destination."+x.Field})).ToList();
  if(source.PartSourceVersion!=destination.PartSourceVersion)issues.Add(new("partId","ReferenceChangedDuringPreview","Source/destination observations must target the same part version."));
  var sourceCurrency=await CurrencyAsync(sourceContext,ct);var destCurrency=await CurrencyAsync(destContext,ct);
  if(!sourceCurrency.HasValue || !destCurrency.HasValue || sourceCurrency!=destCurrency || (r.CurrencyId.HasValue && r.CurrencyId!=sourceCurrency))issues.Add(new("currencyId","TransferCurrencyIncompatible","Same known observed currency is required for this single-company transfer illustration."));
  var sourceInventory=Role(source,PostingRole.InventoryAsset);var destinationInventory=Role(destination,PostingRole.InventoryAsset);issues.AddRange(RoleIssues(sourceInventory).Select(x=>x with{Field="source."+x.Field}));issues.AddRange(RoleIssues(destinationInventory).Select(x=>x with{Field="destination."+x.Field}));RoleResolution? transit=null;
  if(r.UseTransit)
  {
   // Company-default transit account is independently resolved; neither warehouse inventory account substitutes for it.
   transit=await TransitAsync(scope,r.PartId,r.EffectiveDate,sourceCurrency,ct);issues.AddRange(RoleIssues(transit));
  }
  return new(!issues.Any(x=>x.Severity=="Error"),"Transfer",null,source,destination,null,transit,TransactionResolver.TransferLines(r.Value,sourceInventory,destinationInventory,transit,sourceContext,destContext),issues);
 }
}
