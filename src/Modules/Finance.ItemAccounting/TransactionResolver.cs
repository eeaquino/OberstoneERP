using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public static class TransactionResolver
{
 public static RoleResolution Explicit(ResolutionContext context,RoleMapping mapping,IReadOnlyList<AccountProjection> accounts,IReadOnlyList<DimensionProjection> dimensions,SourceTrace trace,Guid? currencyId)
 {
  var issues=new List<ValidationIssue>();AccountProjection? account=null;DimensionProjection? cost=null,profit=null;
  if(mapping.Mode!=MappingMode.Override || !AccountingResolver.ValidShape(mapping))issues.Add(new(mapping.Role.ToString(),"InvalidTransactionOverride","An explicit transaction mapping must be Override with a selected account and positive source versions."));
  else
  {
   account=accounts.SingleOrDefault(x=>x.Id==mapping.AccountId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId);
   if(account is null || account.Version<mapping.RequiredAccountVersion)issues.Add(new(mapping.Role.ToString(),"ReferenceNotReady","Selected account evidence is unknown or below selected source version."));
   else
   {
    if(!account.IsActive || !account.IsPostingAllowed || !AccountingResolver.Decode<string>(account.AllowedRolesJson).Contains(mapping.Role.ToString()) || (account.OpenedDate.HasValue && context.EffectiveDate<account.OpenedDate) || (account.ClosedDate.HasValue && context.EffectiveDate>=account.ClosedDate))issues.Add(new(mapping.Role.ToString(),"AccountNotEligible","Explicit account is inactive, nonposting, wrong-role or outside effectivity; no fallback."));
    if(account.CurrencyId.HasValue && account.CurrencyId!=currencyId)issues.Add(new(mapping.Role.ToString(),"AccountCurrencyIncompatible","Explicit account currency must match observed transaction costing currency."));
    if((account.RequiresCostCenter && !mapping.CostCenterId.HasValue)||(account.RequiresProfitCenter && !mapping.ProfitCenterId.HasValue))issues.Add(new(mapping.Role.ToString(),"RequiredDimensionMissing","Required cost/profit center must be explicitly established."));
   }
   if(mapping.CostCenterId.HasValue){cost=dimensions.SingleOrDefault(x=>x.Id==mapping.CostCenterId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.Kind=="CostCenter");var issue=AccountingResolver.DimensionIssue(context,mapping.CostCenterId.Value,"CostCenter",mapping.RequiredCostCenterVersion,dimensions);if(issue is not null)issues.Add(issue);}
   if(mapping.ProfitCenterId.HasValue){profit=dimensions.SingleOrDefault(x=>x.Id==mapping.ProfitCenterId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.Kind=="ProfitCenter");var issue=AccountingResolver.DimensionIssue(context,mapping.ProfitCenterId.Value,"ProfitCenter",mapping.RequiredProfitCenterVersion,dimensions);if(issue is not null)issues.Add(issue);}
  }
  return new(mapping.Role,account?.Id,account?.Code,account?.Name,[trace],issues,State(account?.Version,account?.ObservedAt,mapping.RequiredAccountVersion),account?.RequiresCostCenter??false,account?.RequiresProfitCenter??false,true,mapping.CostCenterId,mapping.ProfitCenterId,State(cost?.Version,cost?.ObservedAt,mapping.RequiredCostCenterVersion),State(profit?.Version,profit?.ObservedAt,mapping.RequiredProfitCenterVersion),mapping.RequiredAccountVersion,mapping.RequiredCostCenterVersion,mapping.RequiredProfitCenterVersion);
 }
 static ReferenceState? State(long? version,DateTimeOffset? observed,long required)=>version.HasValue?new(version<required?"Stale":"Observed",version.Value,observed):null;
 public static RoleResolution Adjustment(ResolutionContext context,AdjustmentTypeProjection? type,long requiredTypeVersion,decimal signedValue,IReadOnlyList<AdjustmentPostingPolicy> policies,RoleMapping? transactionOverride,IReadOnlyList<AccountProjection> accounts,IReadOnlyList<DimensionProjection> dimensions,Guid? currencyId,IReadOnlyList<CurrencyProjection>? currencies=null)
 {
  var role=signedValue>0?PostingRole.InventoryAdjustmentGain:PostingRole.InventoryAdjustmentLoss;
  RoleResolution Block(string code,string message,IReadOnlyList<SourceTrace>? trace=null)=>new(role,null,null,null,trace??[],[new("adjustmentTypeId",code,message)],type is null?null:new("Observed",type.Version,type.ObservedAt),IsRequired:true);
  if(signedValue==0)return Block("AdjustmentValueRequired","Signed total value must be nonzero.");
  if(type is null || type.TenantId!=context.TenantId || type.CompanyId!=context.CompanyId || requiredTypeVersion<=0 || type.Version<requiredTypeVersion)return Block("ReferenceNotReady","Adjustment type evidence has not reached selected version.");
  if(!type.IsActive || (signedValue>0 && !type.AllowsPositive) || (signedValue<0 && !type.AllowsNegative))return Block("AdjustmentTypeNotEligible","Adjustment type is retired or does not allow the requested direction.");
  if(transactionOverride is not null)
  {
   if(transactionOverride.Role!=role)return Block("InvalidTransactionOverride","Authorized adjustment override must match the signed gain/loss role.",[new("TransactionOverride",context.PartId,0,null,null,transactionOverride.Mode)]);
   return Explicit(context,transactionOverride,accounts,dimensions,new("TransactionOverride",context.PartId,0,null,null,MappingMode.Override,"Authorized transaction override",new("Observed",type.Version,type.ObservedAt)),currencyId);
  }
  var candidates=policies.Where(x=>x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.IsActive && x.IsReleased && x.AdjustmentTypeId==type.Id && x.EffectiveFrom<=context.EffectiveDate && (x.EffectiveTo==null || context.EffectiveDate<x.EffectiveTo) && (x.SiteId==null || x.SiteId==context.SiteId)).ToArray();
  var site=candidates.Where(x=>x.SiteId.HasValue).ToArray();var tier=site.Length>0?site:candidates.Where(x=>!x.SiteId.HasValue).ToArray();
  if(tier.Length>1)return Block("AmbiguousAdjustmentPolicy","Multiple equally specific released adjustment-type policies.");
  if(tier.Length==0)return Block("AdjustmentPolicyMissing","No released adjustment-type posting policy; generic part adjustment mappings are never a fallback.");
  var policy=tier[0];var trace=new SourceTrace("AdjustmentTypePolicy",policy.Id,policy.Version,policy.FamilyId,policy.Revision,MappingMode.Override,policy.Name,new("Observed",type.Version,type.ObservedAt));
  if(policy.RequiredTypeVersion<=0 || type.Version<policy.RequiredTypeVersion)return Block("ReferenceNotReady","Policy pins unavailable adjustment-type evidence.",[trace]);
  if(policy.CurrencyId.HasValue)
  {
   if(policy.CurrencyId!=currencyId)return Block("PolicyCurrencyIncompatible","Explicit type policy currency differs from observed transaction currency; no fallback.",[trace]);
   var currency=currencies?.SingleOrDefault(x=>x.Id==policy.CurrencyId && x.TenantId==context.TenantId && x.CompanyId==Guid.Empty);
   if(currency is null || !currency.IsActive || policy.RequiredCurrencyVersion<=0 || currency.Version<policy.RequiredCurrencyVersion)return Block("ReferenceNotReady","Policy selected currency evidence is unknown, retired or stale.",[trace]);
  }
  var mappings=AccountingResolver.Decode<RoleMapping>(policy.MappingsJson).Where(x=>x.Role==role).ToArray();
  if(mappings.Length!=1)return Block("AdjustmentPolicyInvalid","Policy lacks one unambiguous explicit mapping for requested direction; no generic fallback.",[trace]);
  return Explicit(context,mappings[0],accounts,dimensions,trace,currencyId);
 }
 public static IReadOnlyList<PreviewLine> AdjustmentLines(decimal signedValue,RoleResolution inventory,RoleResolution offset,ResolutionContext context)
 {
  var amount=Math.Abs(signedValue);
  return signedValue>0?[Line("Debit",inventory,amount,"Adjustment",context),Line("Credit",offset,amount,"Adjustment",context)]:[Line("Debit",offset,amount,"Adjustment",context),Line("Credit",inventory,amount,"Adjustment",context)];
 }
 public static IReadOnlyList<PreviewLine> TransferLines(decimal value,RoleResolution source,RoleResolution destination,RoleResolution? transit,ResolutionContext sourceContext,ResolutionContext destinationContext)
 {
  var amount=Math.Abs(value);
  return transit is null?[Line("Debit",destination,amount,"Transfer",destinationContext),Line("Credit",source,amount,"Transfer",sourceContext)]:[Line("Debit",transit,amount,"Dispatch",sourceContext),Line("Credit",source,amount,"Dispatch",sourceContext),Line("Debit",destination,amount,"Receive",destinationContext),Line("Credit",transit,amount,"Receive",destinationContext)];
 }
 static PreviewLine Line(string side,RoleResolution role,decimal amount,string stage,ResolutionContext context)=>new(side,role.Role,role.AccountId,amount,stage,context.SiteId,context.WarehouseId,role.Trace,role.Reference,role.IsEligible);
}
