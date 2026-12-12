using System.Text.Json;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed record ResolutionContext(Guid TenantId, Guid CompanyId, Guid PartId, Guid? SiteId, Guid? WarehouseId, DateOnly EffectiveDate);
public sealed record SourceTrace(string Kind, Guid Id, long Version, Guid? ProfileId, long? ProfileVersion, MappingMode Mode, string? SourceName=null, ReferenceState? SourceReference=null);
public sealed record RoleResolution(PostingRole Role, Guid? AccountId, string? Code, string? Name, IReadOnlyList<SourceTrace> Trace, IReadOnlyList<ValidationIssue> Issues, ReferenceState? Reference, bool RequiresCostCenter=false, bool RequiresProfitCenter=false, bool IsRequired=false, Guid? CostCenterId=null, Guid? ProfitCenterId=null, ReferenceState? CostCenterReference=null, ReferenceState? ProfitCenterReference=null, long RequiredAccountVersion=0, long RequiredCostCenterVersion=0, long RequiredProfitCenterVersion=0)
{
 public bool IsEligible => AccountId.HasValue && Issues.Count==0;
}
public sealed record AccountingResolution(bool IsReady, long PartSourceVersion, IReadOnlyList<RoleResolution> Roles, IReadOnlyList<ValidationIssue> Issues, ResolutionContext? Context=null)
{
 public string? ItemType { get; init; }
 public string? ProductType { get; init; }
 public ReferenceState? PartReference { get; init; }
 public ReferenceState? CompanyReference { get; init; }
 public Guid? BaseCurrencyId { get; init; }
 public ReferenceState? BaseCurrencyReference { get; init; }
 public Guid? TransactionCurrencyId { get; init; }
 public ReferenceState? TransactionCurrencyReference { get; init; }
 public IReadOnlyList<PostingRole> RequiredRoles => Roles.Where(x=>x.IsRequired).Select(x=>x.Role).ToArray();
}
public static class AccountingResolver
{
 public static bool ValidShape(RoleMapping x)=>Enum.IsDefined(x.Role) && Enum.IsDefined(x.Mode) && (x.Mode==MappingMode.Override ? x.AccountId.HasValue && x.AccountId!=Guid.Empty && x.RequiredAccountVersion>0 && (x.CostCenterId.HasValue ? x.CostCenterId!=Guid.Empty && x.RequiredCostCenterVersion>0 : x.RequiredCostCenterVersion==0) && (x.ProfitCenterId.HasValue ? x.ProfitCenterId!=Guid.Empty && x.RequiredProfitCenterVersion>0 : x.RequiredProfitCenterVersion==0) : !x.AccountId.HasValue && x.RequiredAccountVersion==0 && !x.CostCenterId.HasValue && !x.ProfitCenterId.HasValue && x.RequiredCostCenterVersion==0 && x.RequiredProfitCenterVersion==0);
 public static ValidationIssue? DimensionIssue(ResolutionContext context,Guid id,string kind,long requiredVersion,IReadOnlyList<DimensionProjection> dimensions)
 {
  if(requiredVersion<=0)return new(kind,"ReferenceNotReady","Selected dimension source version is required.");
  var seen=new HashSet<Guid>();Guid? current=id;var first=true;
  while(current.HasValue)
  {
   if(!seen.Add(current.Value))return new(kind,"DimensionCycle","Projected dimension hierarchy is cyclic.");
   if(seen.Count>128)return new(kind,"HierarchyTooDeep","Dimension hierarchy exceeds 128 levels.");
   var row=dimensions.SingleOrDefault(x=>x.Id==current && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.Kind==kind);
   if(row is null || (first && row.Version<requiredVersion))return new(kind,"ReferenceNotReady","Selected dimension or parent has not reached required reference evidence.");
   if(!row.IsActive || (row.EffectiveFrom.HasValue && context.EffectiveDate<row.EffectiveFrom) || (row.EffectiveTo.HasValue && context.EffectiveDate>=row.EffectiveTo))return new(kind,"DimensionNotEligible","Selected dimension hierarchy is inactive or outside business-date effectivity.");
   first=false;current=row.ParentId;
  }
  return null;
 }
 public static T[] Decode<T>(string json) => JsonSerializer.Deserialize<T[]>(json) ?? [];
 public static PostingRole[] RequiredRoles(PartProjection part)
 {
  var roles = new List<PostingRole>();
  if(part.IsStocked) roles.AddRange([PostingRole.InventoryAsset,PostingRole.CostOfGoodsSold]);
  if(part.IsSellable) roles.Add(PostingRole.SalesRevenue);
  if(part.IsPurchasable) roles.Add(part.IsStocked ? PostingRole.PurchaseAccrual : PostingRole.PurchaseExpense);
  if(part.IsManufactured) roles.AddRange([PostingRole.WIP,PostingRole.MaterialAbsorption,PostingRole.LaborAbsorption,PostingRole.OverheadAbsorption]);
  if(part.IsSubcontract)roles.AddRange([PostingRole.SubcontractExpense,PostingRole.SubcontractAccrual]);
  return roles.Distinct().ToArray();
 }
 public static AccountingResolution Resolve(ResolutionContext context, PartProjection? part, IReadOnlyList<GroupProjection> groups, IReadOnlyList<AccountingAssignment> assignments, IReadOnlyList<PostingProfile> profiles, IReadOnlyList<PostingGroup> postingGroups, IReadOnlyList<AccountProjection> accounts, IReadOnlyList<RoleMapping>? draft=null,IReadOnlyList<PostingRole>? additionalRequired=null,IReadOnlyList<DimensionProjection>? dimensions=null)
 {
  var global = new List<ValidationIssue>();
  if(draft is not null && (draft.Select(x=>x.Role).Distinct().Count()!=draft.Count || draft.Any(x=>!Enum.IsDefined(x.Role)||!Enum.IsDefined(x.Mode)|| (x.Mode!=MappingMode.Override && (x.AccountId.HasValue || x.RequiredAccountVersion!=0 || x.CostCenterId.HasValue || x.ProfitCenterId.HasValue)))))global.Add(new("draftOverrides","InvalidMapping","Draft mappings contain unknown/duplicate roles, unknown modes, or values on Inherit/NotApplicable."));
  if(part is null || part.TenantId!=context.TenantId || part.CompanyId!=context.CompanyId || !part.IsActive)
   return new(false,part?.Version??0,[],[new("partId","ReferenceNotReady","Part projection is missing, inactive or outside scope.")],context);
  if(!part.ClassificationKnown)global.Add(new("part","ClassificationPolicyNotReady","Unknown classification/lifecycle cannot establish posting requirements."));
  var required=RequiredRoles(part).Concat(additionalRequired??[]).Distinct().ToArray();
  if(required.Length==0) global.Add(new("part","PolicyNotReady","No supported transaction policy is established for this part."));
  var chain=new List<Guid>(); var visited=new HashSet<Guid>(); var current=part.GroupId;
  while(current.HasValue)
  {
   if(!visited.Add(current.Value)) {global.Add(new("groupId","GroupCycle","Group hierarchy is cyclic."));break;}
   var g=groups.SingleOrDefault(x=>x.Id==current && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId);
   if(g is null || !g.IsActive) {global.Add(new("groupId","ReferenceNotReady","Group hierarchy is missing or inactive."));break;}
   chain.Add(g.Id); current=g.ParentId;
  }
  var effective=assignments.Where(x=>x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.IsActive && x.EffectiveFrom<=context.EffectiveDate && (!x.EffectiveTo.HasValue || context.EffectiveDate<x.EffectiveTo) && (!x.SiteId.HasValue || x.SiteId==context.SiteId)).ToArray();
  var results=new List<RoleResolution>();
  foreach(var role in Enum.GetValues<PostingRole>())
  {
   var trace=new List<SourceTrace>();var issues=new List<ValidationIssue>();RoleMapping? selected=draft?.FirstOrDefault(x=>x.Role==role && x.Mode!=MappingMode.Inherit);
   if(selected is not null) trace.Add(new("Draft",context.PartId,0,null,null,selected.Mode));
   var draftEntries=draft?.Where(x=>x.Role==role).ToArray()??[];
   if(draftEntries.Length>1 || draftEntries.Any(x=>!ValidShape(x))){issues.Add(new(role.ToString(),"InvalidMapping","Malformed or duplicate draft role mapping; no fallback."));selected=null;}
   var tiers=new List<AccountingAssignment[]>();
   void Add(AssignmentTarget kind,Guid id,bool site=true)
   { if(site && context.SiteId.HasValue) tiers.Add(effective.Where(x=>x.TargetKind==kind && x.TargetId==id && x.SiteId==context.SiteId).ToArray());tiers.Add(effective.Where(x=>x.TargetKind==kind && x.TargetId==id && x.SiteId==null).ToArray()); }
   if(role==PostingRole.InventoryAsset && context.WarehouseId.HasValue) Add(AssignmentTarget.Warehouse,context.WarehouseId.Value);
   Add(AssignmentTarget.Part,part.Id);
   var partPostingGroups=effective.Where(x=>x.TargetKind==AssignmentTarget.Part && x.TargetId==part.Id && x.PostingGroupId.HasValue).OrderByDescending(x=>x.SiteId.HasValue).ToArray();
   foreach(var partPg in partPostingGroups)
   {
    var pg=postingGroups.SingleOrDefault(x=>x.Id==partPg.PostingGroupId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.IsActive);
    if(pg is null) tiers.Add([new AccountingAssignment{TargetKind=AssignmentTarget.PostingGroup,TargetId=partPg.PostingGroupId!.Value,ProfileId=Guid.Empty}]);
    else
    {
     var ga=effective.Where(x=>x.TargetKind==AssignmentTarget.PostingGroup && x.TargetId==pg.Id).ToArray();
     if(ga.Length==0)tiers.Add([new AccountingAssignment{TargetKind=AssignmentTarget.PostingGroup,TargetId=pg.Id,ProfileId=Guid.Empty}]);
     else Add(AssignmentTarget.PostingGroup,pg.Id);
    }
   }
   foreach(var id in chain) Add(AssignmentTarget.ItemGroup,id);
   if(part.FamilyId.HasValue) Add(AssignmentTarget.ProductFamily,part.FamilyId.Value);
   Add(AssignmentTarget.Company,context.CompanyId,false);
   foreach(var tier in tiers)
   {
    if(selected is not null || issues.Count>0) break;
    if(tier.Length>1) {issues.Add(new(role.ToString(),"AmbiguousAssignment","Multiple equally specific effective assignments."));break;}
    if(tier.Length==0) continue;
    var a=tier[0]; var profile=a.ProfileId.HasValue ? profiles.SingleOrDefault(x=>x.Id==a.ProfileId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId) : null;
    if(a.ProfileId.HasValue && (profile is null || !profile.IsActive || !profile.IsReleased || a.ProfileVersion<=0 || profile.Version<a.ProfileVersion)) {issues.Add(new(role.ToString(),"ReferenceNotReady","Explicit profile is unavailable, inactive, unreleased or stale."));break;}
    var explicitMappings=Decode<RoleMapping>(a.OverridesJson).Where(x=>x.Role==role).ToArray();
    if(explicitMappings.Length>1 || explicitMappings.Any(x=>!ValidShape(x))){issues.Add(new(role.ToString(),"InvalidMapping","Explicit assignment contains duplicate or malformed role mapping; no fallback."));break;}
    var mapping=explicitMappings.SingleOrDefault();
    if(mapping is null || mapping.Mode==MappingMode.Inherit)
    {
     RoleMapping[] profileMappings=profile is null?[]:Decode<RoleMapping>(profile.MappingsJson).Where(x=>x.Role==role).ToArray();
     if(profileMappings.Length>1 || profileMappings.Any(x=>!ValidShape(x))){issues.Add(new(role.ToString(),"InvalidMapping","Explicit profile contains duplicate or malformed role mapping; no fallback."));break;}
     mapping=profileMappings.SingleOrDefault();
    }
    var sourceGroup=groups.SingleOrDefault(x=>x.Id==a.TargetId);var sourceName=a.TargetKind==AssignmentTarget.Part?part.Name:sourceGroup?.Name??postingGroups.SingleOrDefault(x=>x.Id==a.TargetId)?.Name??profile?.Name;
    var sourceReference=a.TargetKind==AssignmentTarget.Part?new ReferenceState("Observed",part.Version,part.ObservedAt):sourceGroup is not null?new ReferenceState("Observed",sourceGroup.Version,sourceGroup.ObservedAt):null;
    trace.Add(new(a.TargetKind.ToString(),a.TargetId,a.Version,profile?.Id,profile?.Version,mapping?.Mode??MappingMode.Inherit,sourceName,sourceReference));
    if(mapping?.Mode!=MappingMode.Inherit && mapping is not null) selected=mapping;
   }
   AccountProjection? account=null;
   if(selected?.Mode==MappingMode.NotApplicable && required.Contains(role)) issues.Add(new(role.ToString(),"RequiredRoleNotApplicable","Required role cannot be NotApplicable."));
   if(selected?.Mode==MappingMode.Override)
   {
    account=accounts.SingleOrDefault(x=>x.Id==selected.AccountId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId);
    if(selected.RequiredAccountVersion<=0 || account is null || account.Version<selected.RequiredAccountVersion) issues.Add(new(role.ToString(),"ReferenceNotReady","Selected account projection has not reached required version."));
    else if(!account.IsActive || !account.IsPostingAllowed || (account.OpenedDate.HasValue && context.EffectiveDate<account.OpenedDate) || (account.ClosedDate.HasValue && context.EffectiveDate>=account.ClosedDate) || !Decode<string>(account.AllowedRolesJson).Contains(role.ToString())) issues.Add(new(role.ToString(),"AccountNotEligible","Explicit account is inactive, non-posting or ineligible; no fallback is permitted."));
    else if((account.RequiresCostCenter && !selected.CostCenterId.HasValue) || (account.RequiresProfitCenter && !selected.ProfitCenterId.HasValue)) issues.Add(new(role.ToString(),"RequiredDimensionMissing","Required dimension policy is missing."));
    if(selected.CostCenterId.HasValue){var issue=DimensionIssue(context,selected.CostCenterId.Value,"CostCenter",selected.RequiredCostCenterVersion,dimensions??[]);if(issue is not null)issues.Add(issue with {Field=role+".costCenterId"});}
    if(selected.ProfitCenterId.HasValue){var issue=DimensionIssue(context,selected.ProfitCenterId.Value,"ProfitCenter",selected.RequiredProfitCenterVersion,dimensions??[]);if(issue is not null)issues.Add(issue with {Field=role+".profitCenterId"});}
   }
   if(selected is null && required.Contains(role) && issues.Count==0) issues.Add(new(role.ToString(),"AccountMappingMissing","Required role has no effective mapping."));
   var costDimension=dimensions?.SingleOrDefault(x=>x.Id==selected?.CostCenterId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.Kind=="CostCenter");
   var profitDimension=dimensions?.SingleOrDefault(x=>x.Id==selected?.ProfitCenterId && x.TenantId==context.TenantId && x.CompanyId==context.CompanyId && x.Kind=="ProfitCenter");
   results.Add(new(role,account?.Id,account?.Code,account?.Name,trace,issues,account is null?null:new ReferenceState(account.Version<(selected?.RequiredAccountVersion??0)?"Stale":"Observed",account.Version,account.ObservedAt),account?.RequiresCostCenter??false,account?.RequiresProfitCenter??false,required.Contains(role),selected?.CostCenterId,selected?.ProfitCenterId,costDimension is null?null:new ReferenceState(costDimension.Version<(selected?.RequiredCostCenterVersion??0)?"Stale":"Observed",costDimension.Version,costDimension.ObservedAt),profitDimension is null?null:new ReferenceState(profitDimension.Version<(selected?.RequiredProfitCenterVersion??0)?"Stale":"Observed",profitDimension.Version,profitDimension.ObservedAt),selected?.RequiredAccountVersion??0,selected?.RequiredCostCenterVersion??0,selected?.RequiredProfitCenterVersion??0));
  }
  return new(global.Count==0 && results.All(x=>x.Issues.Count==0),part.Version,results,global,context);
 }
}
