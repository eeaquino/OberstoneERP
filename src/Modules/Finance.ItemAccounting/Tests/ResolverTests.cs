using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Http;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ItemAccounting;
using Xunit;
namespace OberstoneERP.Tests.Finance;
public sealed class AccountingResolverTests
{
 readonly Guid tenant=Guid.NewGuid(),company=Guid.NewGuid(),partId=Guid.NewGuid(),site=Guid.NewGuid(),warehouse=Guid.NewGuid();
 readonly DateOnly date=new(2026,7,1);
 PartProjection Part()=>new(){Id=partId,TenantId=tenant,CompanyId=company,IsActive=true,Version=3,IsStocked=true};
 AccountProjection Account(bool active=true)=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=5,IsActive=active,IsPostingAllowed=true,AllowedRolesJson=JsonSerializer.Serialize(new[]{"InventoryAsset","CostOfGoodsSold","WIP"})};
 AccountingAssignment Assignment(AssignmentTarget kind,Guid target,AccountProjection account,Guid? siteId=null,PostingRole role=PostingRole.InventoryAsset,MappingMode mode=MappingMode.Override)=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,IsActive=true,Version=1,TargetKind=kind,TargetId=target,SiteId=siteId,EffectiveFrom=date.AddDays(-1),OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(role,mode,mode==MappingMode.Override?account.Id:null,mode==MappingMode.Override?account.Version:0)})};
 AccountingResolution Resolve(PartProjection p,AccountingAssignment[] assignments,AccountProjection[] accounts,GroupProjection[]? groups=null,PostingProfile[]? profiles=null,PostingGroup[]? postingGroups=null,RoleMapping[]? draft=null,DimensionProjection[]? dimensions=null)=>AccountingResolver.Resolve(new(tenant,company,partId,site,warehouse,date),p,groups??[],assignments,profiles??[],postingGroups??[],accounts,draft,null,dimensions);
 static RoleResolution Inventory(AccountingResolution r)=>r.Roles.Single(x=>x.Role==PostingRole.InventoryAsset);
 [Fact] public void WarehouseInventoryPrecedesPartSiteButNotOtherRoles()
 {
  var wh=Account();var part=Account();var partSite=Assignment(AssignmentTarget.Part,partId,part,site);
  // One effective assignment owns every role at a target/site tier. Separate rows for inventory and COGS would intentionally conflict.
  partSite.OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,MappingMode.Override,part.Id,part.Version),new RoleMapping(PostingRole.CostOfGoodsSold,MappingMode.Override,part.Id,part.Version)});
  var r=Resolve(Part(),[Assignment(AssignmentTarget.Warehouse,warehouse,wh),partSite],[wh,part]);
  Assert.Equal(wh.Id,Inventory(r).AccountId);Assert.Equal(part.Id,r.Roles.Single(x=>x.Role==PostingRole.CostOfGoodsSold).AccountId);
 }
 [Fact] public void PartSitePrecedesCompanyPart()
 {
  var a=Account();var b=Account();Assert.Equal(a.Id,Inventory(Resolve(Part(),[Assignment(AssignmentTarget.Part,partId,b),Assignment(AssignmentTarget.Part,partId,a,site)],[a,b])).AccountId);
 }
 [Fact] public void InactiveExplicitAccountNeverFallsBack()
 {
  var a=Account(false);var b=Account();var r=Resolve(Part(),[Assignment(AssignmentTarget.Part,partId,a),Assignment(AssignmentTarget.Company,company,b)],[a,b]);Assert.False(r.IsReady);Assert.Equal(a.Id,Inventory(r).AccountId);Assert.Contains(Inventory(r).Issues,x=>x.Code=="AccountNotEligible");
 }
 [Fact] public void RequiredNotApplicableDoesNotFallBack()
 {
  var a=Account();var r=Resolve(Part(),[Assignment(AssignmentTarget.Part,partId,a,mode:MappingMode.NotApplicable),Assignment(AssignmentTarget.Company,company,a)],[a]);Assert.Null(Inventory(r).AccountId);Assert.Contains(Inventory(r).Issues,x=>x.Code=="RequiredRoleNotApplicable");
 }
 [Fact] public void InheritFallsThrough()
 {
  var a=Account();var r=Resolve(Part(),[Assignment(AssignmentTarget.Part,partId,a,mode:MappingMode.Inherit),Assignment(AssignmentTarget.Company,company,a)],[a]);Assert.Equal(a.Id,Inventory(r).AccountId);Assert.Equal(2,Inventory(r).Trace.Count);
 }
 [Fact] public void EqualSpecificityConflictBlocks()
 {
  var a=Account();var r=Resolve(Part(),[Assignment(AssignmentTarget.Part,partId,a),Assignment(AssignmentTarget.Part,partId,a)],[a]);Assert.Contains(Inventory(r).Issues,x=>x.Code=="AmbiguousAssignment");Assert.Null(Inventory(r).AccountId);
 }
 [Fact] public void EffectiveToIsExclusive()
 {
  var a=Account();var row=Assignment(AssignmentTarget.Part,partId,a);row.EffectiveTo=date;Assert.Null(Inventory(Resolve(Part(),[row],[a])).AccountId);
 }
 [Fact] public void GroupCycleBlocksEvenWhenPartHasAccount()
 {
  var a=Account();var p=Part();var group=Guid.NewGuid();p.GroupId=group;var g=new GroupProjection{Id=group,TenantId=tenant,CompanyId=company,IsActive=true,ParentId=group};var r=Resolve(p,[Assignment(AssignmentTarget.Part,partId,a)],[a],[g]);Assert.False(r.IsReady);Assert.Contains(r.Issues,x=>x.Code=="GroupCycle");
 }
 [Fact] public void NearestGroupPrecedesAncestorAndFamily()
 {
  var a=Account();var b=Account();var p=Part();var direct=Guid.NewGuid();var ancestor=Guid.NewGuid();var family=Guid.NewGuid();p.GroupId=direct;p.FamilyId=family;
  var groups=new[]{new GroupProjection{Id=direct,TenantId=tenant,CompanyId=company,IsActive=true,ParentId=ancestor},new GroupProjection{Id=ancestor,TenantId=tenant,CompanyId=company,IsActive=true}};
  var r=Resolve(p,[Assignment(AssignmentTarget.ItemGroup,ancestor,b,site),Assignment(AssignmentTarget.ItemGroup,direct,a),Assignment(AssignmentTarget.ProductFamily,family,b)],[a,b],groups);Assert.Equal(a.Id,Inventory(r).AccountId);
 }
 [Fact] public void UnknownOrStaleExplicitAccountBlocks()
 {
  var a=Account();var row=Assignment(AssignmentTarget.Part,partId,a);a.Version--;var r=Resolve(Part(),[row],[a]);Assert.Contains(Inventory(r).Issues,x=>x.Code=="ReferenceNotReady");var unknown=Resolve(Part(),[row],[]);Assert.Contains(Inventory(unknown).Issues,x=>x.Code=="ReferenceNotReady");
 }
 [Fact] public void CompanyPartOverridePrecedesSiteAssignedPostingGroup()
 {
  var a=Account();var b=Account();var pg=new PostingGroup{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,IsActive=true};var pr=new PostingProfile{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=1,IsActive=true,IsReleased=true,MappingsJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,MappingMode.Override,b.Id,b.Version)})};var assigned=Assignment(AssignmentTarget.Part,partId,a,site,mode:MappingMode.Inherit);assigned.PostingGroupId=pg.Id;var gm=Assignment(AssignmentTarget.PostingGroup,pg.Id,b,site,mode:MappingMode.Inherit);gm.ProfileId=pr.Id;gm.ProfileVersion=pr.Version;
  Assert.Equal(a.Id,Inventory(Resolve(Part(),[assigned,Assignment(AssignmentTarget.Part,partId,a),gm],[a,b],profiles:[pr],postingGroups:[pg])).AccountId);
 }
 [Fact] public void MalformedExplicitModeBlocksWithoutFallback()
 {
  var a=Account();var row=Assignment(AssignmentTarget.Part,partId,a);row.OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,(MappingMode)99,a.Id,a.Version)});var r=Resolve(Part(),[row,Assignment(AssignmentTarget.Company,company,a)],[a]);Assert.Null(Inventory(r).AccountId);Assert.Contains(Inventory(r).Issues,x=>x.Code=="InvalidMapping");
 }
 [Fact] public void MalformedDraftInheritDoesNotUseStoredFallback()
 {
  var a=Account();var r=Resolve(Part(),[Assignment(AssignmentTarget.Company,company,a)],[a],draft:[new RoleMapping(PostingRole.InventoryAsset,MappingMode.Inherit,a.Id,a.Version)]);Assert.False(r.IsReady);Assert.Null(Inventory(r).AccountId);Assert.Contains(Inventory(r).Issues,x=>x.Code=="InvalidMapping");
 }
 [Fact] public void RequiredKnownActiveDimensionIsEligible()
 {
  var a=Account();a.RequiresCostCenter=true;var d=new DimensionProjection{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Kind="CostCenter",Version=4,IsActive=true};var row=Assignment(AssignmentTarget.Part,partId,a);row.OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,MappingMode.Override,a.Id,a.Version,d.Id,RequiredCostCenterVersion:d.Version)});var r=Resolve(Part(),[row],[a],dimensions:[d]);Assert.True(Inventory(r).IsEligible);Assert.Empty(Inventory(r).Issues);Assert.Equal(4,Inventory(r).CostCenterReference!.SourceVersion);
 }
 [Fact] public void UnknownStaleOrInactiveExplicitDimensionBlocksWithoutFallback()
 {
  var a=Account();var d=new DimensionProjection{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Kind="CostCenter",Version=3,IsActive=true};var row=Assignment(AssignmentTarget.Part,partId,a);row.OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,MappingMode.Override,a.Id,a.Version,d.Id,RequiredCostCenterVersion:4)});var lower=Assignment(AssignmentTarget.Company,company,a);var r=Resolve(Part(),[row,lower],[a],dimensions:[d]);Assert.False(Inventory(r).IsEligible);Assert.Contains(Inventory(r).Issues,x=>x.Code=="ReferenceNotReady");d.Version=4;d.IsActive=false;r=Resolve(Part(),[row,lower],[a],dimensions:[d]);Assert.Contains(Inventory(r).Issues,x=>x.Code=="DimensionNotEligible");
 }
 [Fact] public void DimensionEffectiveToIsExclusiveAndWrongKindIsUnknown()
 {
  var d=new DimensionProjection{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Kind="CostCenter",Version=1,IsActive=true,EffectiveTo=date};var ctx=new ResolutionContext(tenant,company,partId,site,warehouse,date);Assert.Equal("DimensionNotEligible",AccountingResolver.DimensionIssue(ctx,d.Id,"CostCenter",1,[d])!.Code);Assert.Equal("ReferenceNotReady",AccountingResolver.DimensionIssue(ctx,d.Id,"ProfitCenter",1,[d])!.Code);
 }
 [Fact] public void DimensionParentCycleBlocks()
 {
  var d=new DimensionProjection{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Kind="CostCenter",Version=1,IsActive=true};d.ParentId=d.Id;Assert.Equal("DimensionCycle",AccountingResolver.DimensionIssue(new(tenant,company,partId,site,warehouse,date),d.Id,"CostCenter",1,[d])!.Code);
 }
 [Fact] public void UnknownPartCannotBeReady()=>Assert.False(AccountingResolver.Resolve(new(tenant,company,partId,site,warehouse,date),null,[],[],[],[],[]).IsReady);
 [Fact] public void WrongScopeAccountCannotBeReady()
 {
  var a=Account();var row=Assignment(AssignmentTarget.Part,partId,a);a.CompanyId=Guid.NewGuid();Assert.Contains(Inventory(Resolve(Part(),[row],[a])).Issues,x=>x.Code=="ReferenceNotReady");
 }
 [Fact] public void InvalidExplicitProfileNeverFallsBack()
 {
  var a=Account();var row=Assignment(AssignmentTarget.Part,partId,a,mode:MappingMode.Inherit);row.ProfileId=Guid.NewGuid();row.ProfileVersion=4;Assert.Contains(Inventory(Resolve(Part(),[row,Assignment(AssignmentTarget.Company,company,a)],[a])).Issues,x=>x.Code=="ReferenceNotReady");
 }
}

public sealed class TransactionResolverTests
{
 readonly Guid tenant=Guid.NewGuid(),company=Guid.NewGuid(),part=Guid.NewGuid(),site=Guid.NewGuid();readonly DateOnly date=new(2026,7,1);
 ResolutionContext Context()=>new(tenant,company,part,site,null,date);
 AccountProjection Account(bool active=true)=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=2,IsActive=active,IsPostingAllowed=true,AllowedRolesJson=JsonSerializer.Serialize(new[]{"InventoryAsset","InventoryAdjustmentGain","InventoryAdjustmentLoss","InventoryInTransit"})};
 AdjustmentTypeProjection Type()=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=3,IsActive=true,AllowsPositive=true,AllowsNegative=true,AllowManualAdjustment=true};
 RoleMapping Map(AccountProjection a,PostingRole role=PostingRole.InventoryAdjustmentGain)=>new(role,MappingMode.Override,a.Id,a.Version);
 AdjustmentPostingPolicy Policy(AdjustmentTypeProjection type,AccountProjection a,Guid? siteId=null)=>new(){Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=2,FamilyId=Guid.NewGuid(),Revision=1,IsActive=true,IsReleased=true,AdjustmentTypeId=type.Id,RequiredTypeVersion=type.Version,SiteId=siteId,EffectiveFrom=date.AddDays(-1),MappingsJson=JsonSerializer.Serialize(new[]{Map(a),Map(a,PostingRole.InventoryAdjustmentLoss)})};
 [Fact] public void AuthorizedOverridePrecedesReleasedTypePolicy()
 {
  var t=Type();var a=Account();var b=Account();var r=TransactionResolver.Adjustment(Context(),t,t.Version,10,[Policy(t,a)],Map(b),[a,b],[],null);Assert.Equal(b.Id,r.AccountId);Assert.Equal("TransactionOverride",r.Trace.Single().Kind);Assert.True(r.IsEligible);
 }
 [Fact] public void InvalidExplicitTransactionOverrideNeverUsesTypeDefault()
 {
  var t=Type();var a=Account();var b=Account(false);var r=TransactionResolver.Adjustment(Context(),t,t.Version,10,[Policy(t,a)],Map(b),[a,b],[],null);Assert.False(r.IsEligible);Assert.Equal(b.Id,r.AccountId);Assert.Single(r.Trace);Assert.Equal("TransactionOverride",r.Trace[0].Kind);Assert.Contains(r.Issues,x=>x.Code=="AccountNotEligible");
 }
 [Fact] public void SitePolicyPrecedesCompanyAndInvalidExplicitSiteDoesNotFallBack()
 {
  var t=Type();var a=Account();var b=Account(false);var r=TransactionResolver.Adjustment(Context(),t,t.Version,10,[Policy(t,a),Policy(t,b,site)],null,[a,b],[],null);Assert.Equal(b.Id,r.AccountId);Assert.False(r.IsEligible);
 }
 [Fact] public void NoAdjustmentTypePolicyMeansMissingNotGenericFallback()
 {
  var t=Type();var a=Account();var r=TransactionResolver.Adjustment(Context(),t,t.Version,10,[],null,[a],[],null);Assert.Null(r.AccountId);Assert.Contains(r.Issues,x=>x.Code=="AdjustmentPolicyMissing");
 }
 [Fact] public void UnknownStaleInactiveAndWrongDirectionTypeBlock()
 {
  var t=Type();var a=Account();Assert.Contains(TransactionResolver.Adjustment(Context(),null,1,10,[],Map(a),[a],[],null).Issues,x=>x.Code=="ReferenceNotReady");Assert.Contains(TransactionResolver.Adjustment(Context(),t,t.Version+1,10,[],Map(a),[a],[],null).Issues,x=>x.Code=="ReferenceNotReady");t.IsActive=false;Assert.Contains(TransactionResolver.Adjustment(Context(),t,t.Version,10,[],Map(a),[a],[],null).Issues,x=>x.Code=="AdjustmentTypeNotEligible");t.IsActive=true;t.AllowsPositive=false;Assert.Contains(TransactionResolver.Adjustment(Context(),t,t.Version,10,[],Map(a),[a],[],null).Issues,x=>x.Code=="AdjustmentTypeNotEligible");
 }
 [Fact] public void AdjustmentPolicyEffectiveToExclusiveAndAmbiguityBlock()
 {
  var t=Type();var a=Account();var p=Policy(t,a);p.EffectiveTo=date;Assert.Contains(TransactionResolver.Adjustment(Context(),t,t.Version,10,[p],null,[a],[],null).Issues,x=>x.Code=="AdjustmentPolicyMissing");Assert.Contains(TransactionResolver.Adjustment(Context(),t,t.Version,10,[Policy(t,a),Policy(t,a)],null,[a],[],null).Issues,x=>x.Code=="AmbiguousAdjustmentPolicy");
 }
 [Fact] public void ExplicitCurrencyMismatchBlocksWithoutFallback()
 {
  var t=Type();var a=Account();a.CurrencyId=Guid.NewGuid();var r=TransactionResolver.Adjustment(Context(),t,t.Version,10,[],Map(a),[a],[],Guid.NewGuid());Assert.Contains(r.Issues,x=>x.Code=="AccountCurrencyIncompatible");Assert.False(r.IsEligible);
 }
 [Fact] public void SignedAdjustmentAndSeparateTransferStagesBalance()
 {
  var a=Account();var b=Account();var c=Account();var inv=TransactionResolver.Explicit(Context(),Map(a,PostingRole.InventoryAsset),[a],[],new("Warehouse",Guid.NewGuid(),1,null,null,MappingMode.Override),null);var gain=TransactionResolver.Explicit(Context(),Map(b),[b],[],new("AdjustmentTypePolicy",Guid.NewGuid(),1,null,null,MappingMode.Override),null);var loss=TransactionResolver.Explicit(Context(),Map(b,PostingRole.InventoryAdjustmentLoss),[b],[],new("AdjustmentTypePolicy",Guid.NewGuid(),1,null,null,MappingMode.Override),null);
  var up=TransactionResolver.AdjustmentLines(10,inv,gain,Context());Assert.Equal(PostingRole.InventoryAsset,up[0].Role);Assert.Equal(PostingRole.InventoryAdjustmentGain,up[1].Role);var down=TransactionResolver.AdjustmentLines(-10,inv,loss,Context());Assert.Equal(PostingRole.InventoryAdjustmentLoss,down[0].Role);Assert.Equal(PostingRole.InventoryAsset,down[1].Role);
  var dest=TransactionResolver.Explicit(Context(),Map(c,PostingRole.InventoryAsset),[c],[],new("Warehouse",Guid.NewGuid(),1,null,null,MappingMode.Override),null);var transit=TransactionResolver.Explicit(Context(),Map(b,PostingRole.InventoryInTransit),[b],[],new("Company",company,1,Guid.NewGuid(),1,MappingMode.Override),null);var destContext=Context() with{WarehouseId=Guid.NewGuid()};var transfer=TransactionResolver.TransferLines(10,inv,dest,transit,Context(),destContext);Assert.Equal(c.Id,transfer.Single(x=>x.Stage=="Receive" && x.Side=="Debit").AccountId);foreach(var stage in transfer.GroupBy(x=>x.Stage))Assert.Equal(stage.Where(x=>x.Side=="Debit").Sum(x=>x.Amount),stage.Where(x=>x.Side=="Credit").Sum(x=>x.Amount));Assert.Equal(destContext.WarehouseId,transfer.Single(x=>x.Stage=="Receive" && x.Side=="Debit").WarehouseId);
 }
}

public sealed class FinanceTransactionSqliteTests
{
 [Fact] public async Task ReleasedAdjustmentPolicyAndAuthorizedOverrideUseOwnSqliteEvidenceWithoutPreviewWrites()
 {
  await using var f=await Fixture.Create();var policy=await f.Policies.SaveAsync(f.Scope,new(){Code="GAIN",Name="Gain policy",AdjustmentTypeId=f.Type,RequiredTypeVersion=1,EffectiveFrom=f.Date.AddDays(-1),Mappings=[new(PostingRole.InventoryAdjustmentGain,MappingMode.Override,f.Gain,1)]},Context("POST"),default);policy=await f.Policies.ReleaseAsync(f.Scope,policy.Id,Context("POST",policy.Version),default);
  var before=await f.Db.Set<TestOutbox>().CountAsync();var preview=await f.Previews.PreviewAsync(f.Scope,f.Adjustment(),default);Assert.True(preview.IsReady);Assert.Equal(f.Gain,preview.AdjustmentOffset!.AccountId);Assert.Equal("AdjustmentTypePolicy",preview.AdjustmentOffset.Trace.Single().Kind);Assert.Equal(before,await f.Db.Set<TestOutbox>().CountAsync());Assert.Equal(0,await f.Db.Set<ResolutionSnapshot>().CountAsync());
  var request=f.Adjustment();request.TransactionOverride=new(PostingRole.InventoryAdjustmentGain,MappingMode.Override,f.OtherGain,1);var overridden=await f.Previews.PreviewAsync(f.Scope,request,default);Assert.Equal(f.OtherGain,overridden.AdjustmentOffset!.AccountId);Assert.Equal("TransactionOverride",overridden.AdjustmentOffset.Trace[0].Kind);Assert.Equal(before,await f.Db.Set<TestOutbox>().CountAsync());
 }
 [Fact] public async Task OverrideRequiresPermissionAndInvalidExplicitOverrideReturns422WithoutFallback()
 {
  await using var f=await Fixture.Create();var r=f.Adjustment();r.TransactionOverride=new(PostingRole.InventoryAdjustmentGain,MappingMode.Override,f.OtherGain,1);f.Scope.AllowOverride=false;var denied=await Assert.ThrowsAsync<ApiException>(()=>f.Previews.PreviewAsync(f.Scope,r,default));Assert.Equal(403,denied.Status);f.Scope.AllowOverride=true;r.TransactionOverride=new(PostingRole.InventoryAdjustmentGain,MappingMode.Override,Guid.NewGuid(),1);var invalid=await Assert.ThrowsAsync<ApiException>(()=>f.Previews.PreviewAsync(f.Scope,r,default));Assert.Equal(422,invalid.Status);Assert.Equal("ReferenceNotReady",invalid.Code);Assert.Equal(0,await f.Db.Set<TestOutbox>().CountAsync());
 }
 [Fact] public async Task TransferResolvesTwoWarehousesAndSeparateReleasedTransitProvenance()
 {
  await using var f=await Fixture.Create();var before=await f.Db.Set<TestOutbox>().CountAsync();var request=new ResolutionRequest{TransactionKind="Transfer",PartId=f.Part,EffectiveDate=f.Date,SourceSiteId=f.SourceSite,SourceWarehouseId=f.SourceWarehouse,DestinationSiteId=f.DestSite,DestinationWarehouseId=f.DestWarehouse,Quantity=3,Value=120,UseTransit=true};var result=await f.Previews.PreviewAsync(f.Scope,request,default);Assert.True(result.IsReady);Assert.Equal(f.SourceInventory,result.SourceResolution!.Roles.Single(x=>x.Role==PostingRole.InventoryAsset).AccountId);Assert.Equal(f.DestInventory,result.DestinationResolution!.Roles.Single(x=>x.Role==PostingRole.InventoryAsset).AccountId);Assert.Equal(f.Transit,result.TransitAccount!.AccountId);Assert.Equal("Company",result.TransitAccount.Trace.Single().Kind);Assert.NotNull(result.TransitAccount.Trace.Single().ProfileId);Assert.Equal(4,result.Lines.Count);foreach(var stage in result.Lines.GroupBy(x=>x.Stage))Assert.Equal(stage.Where(x=>x.Side=="Debit").Sum(x=>x.Amount),stage.Where(x=>x.Side=="Credit").Sum(x=>x.Amount));Assert.Equal(before,await f.Db.Set<TestOutbox>().CountAsync());
  request.DestinationSiteId=f.SourceSite;result=await f.Previews.PreviewAsync(f.Scope,request,default);Assert.False(result.IsReady);Assert.Contains(result.Issues,x=>x.Field=="destination.warehouseId" && x.Code=="ReferenceNotReady");
 }
 [Fact] public async Task PolicyReleaseEnforcesOverlapImmutabilityAndStrongVersionInSqlite()
 {
  await using var f=await Fixture.Create();AdjustmentPolicySave Save(string code)=>new(){Code=code,Name=code,AdjustmentTypeId=f.Type,RequiredTypeVersion=1,EffectiveFrom=f.Date.AddDays(-1),Mappings=[new(PostingRole.InventoryAdjustmentGain,MappingMode.Override,f.Gain,1)]};var a=await f.Policies.SaveAsync(f.Scope,Save("A"),Context("POST"),default);a=await f.Policies.ReleaseAsync(f.Scope,a.Id,Context("POST",a.Version),default);var b=await f.Policies.SaveAsync(f.Scope,Save("B"),Context("POST"),default);var conflict=await Assert.ThrowsAsync<ApiException>(()=>f.Policies.ReleaseAsync(f.Scope,b.Id,Context("POST",b.Version),default));Assert.Equal(409,conflict.Status);Assert.Equal("OverlappingAdjustmentPolicy",conflict.Code);var update=Save("A");update.Id=a.Id;var immutable=await Assert.ThrowsAsync<ApiException>(()=>f.Policies.SaveAsync(f.Scope,update,Context("PUT",a.Version),default));Assert.Equal("ReleasedImmutable",immutable.Code);var stale=await Assert.ThrowsAsync<ApiException>(()=>f.Policies.ReleaseAsync(f.Scope,b.Id,Context("POST",99),default));Assert.Equal(412,stale.Status);Assert.Equal(1,await f.Db.Set<AdjustmentPostingPolicy>().CountAsync(x=>x.IsReleased));
 }
 [Fact] public async Task NonstockPurchasedAndServiceNeedExpenseRevenueAndBaseCurrencyButNoStockCostingOrManufacturing()
 {
  foreach(var classification in new[]{("Purchased","NonStock"),("Purchased","Service"),("Service","Service")})
  {
   await using var f=await Fixture.Create();var part=await f.Db.Set<PartProjection>().SingleAsync(x=>x.Id==f.Part);part.IsStocked=false;part.IsManufactured=false;part.IsPurchasable=true;part.IsSellable=true;part.ItemType=classification.Item1;part.ProductType=classification.Item2;part.Version=2;f.Db.RemoveRange(await f.Db.Set<CostingProjection>().ToListAsync());var currency=await f.Db.Set<CurrencyProjection>().SingleAsync();
   var expense=new AccountProjection{Id=Guid.NewGuid(),TenantId=f.Scope.TenantId,CompanyId=f.Scope.CompanyId,Version=3,IsActive=true,IsPostingAllowed=true,CurrencyId=currency.Id,AllowedRolesJson=JsonSerializer.Serialize(new[]{"PurchaseExpense"})};var revenue=new AccountProjection{Id=Guid.NewGuid(),TenantId=f.Scope.TenantId,CompanyId=f.Scope.CompanyId,Version=4,IsActive=true,IsPostingAllowed=true,CurrencyId=currency.Id,AllowedRolesJson=JsonSerializer.Serialize(new[]{"SalesRevenue"})};f.Db.AddRange(expense,revenue);var profile=await f.Db.Set<PostingProfile>().SingleAsync();profile.MappingsJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.PurchaseExpense,MappingMode.Override,expense.Id,expense.Version),new RoleMapping(PostingRole.SalesRevenue,MappingMode.Override,revenue.Id,revenue.Version)});await f.Db.SaveChangesAsync();
   var result=await f.Accounting.ResolveAsync(new(f.Scope.TenantId,f.Scope.CompanyId,f.Part,null,null,f.Date),null,default);Assert.True(result.IsReady);Assert.Equal(new[]{PostingRole.SalesRevenue,PostingRole.PurchaseExpense}.OrderBy(x=>x),result.RequiredRoles.OrderBy(x=>x));Assert.Equal(2,result.PartSourceVersion);Assert.Equal(1,result.CompanyReference!.SourceVersion);Assert.Equal(currency.Id,result.BaseCurrencyId);Assert.Equal(currency.Version,result.BaseCurrencyReference!.SourceVersion);Assert.Equal(currency.Id,result.TransactionCurrencyId);Assert.DoesNotContain(result.RequiredRoles,x=>x is PostingRole.InventoryAsset or PostingRole.CostOfGoodsSold or PostingRole.WIP or PostingRole.PurchasePriceVariance or PostingRole.ManufacturingVariance);
   currency.IsActive=false;currency.Version++;await f.Db.SaveChangesAsync();result=await f.Accounting.ResolveAsync(new(f.Scope.TenantId,f.Scope.CompanyId,f.Part,null,null,f.Date),null,default);Assert.False(result.IsReady);Assert.Contains(result.Issues,x=>x.Field=="company.currencyId" && x.Code=="ReferenceNotReady");
  }
 }
 [Fact] public async Task AdjustmentTypeRetirementIgnoresOldSnapshotsAndPersistsReceipts()
 {
  await using var f=await Fixture.Create();var handler=new AdjustmentTypeReferenceHandler(new ReferenceWriter(f.Store,f.Accounting));var m=new OberstoneERP.Modules.Inventory.Costing.Contracts.CostAdjustmentTypeChangedV1{TenantId=f.Scope.TenantId,CompanyId=f.Scope.CompanyId,Id=f.Type,Version=2,Code="GAIN",Name="Gain",Direction="Increase",IsActive=false,IsDeleted=true,AllowManualAdjustment=true};await handler.HandleAsync(m);await handler.HandleAsync(m);await handler.HandleAsync(m with{EventId=Guid.NewGuid(),Version=1,IsActive=true,IsDeleted=false});var type=await f.Db.Set<AdjustmentTypeProjection>().SingleAsync(x=>x.Id==f.Type);Assert.False(type.IsActive);Assert.Equal(2,type.Version);Assert.Equal(2,await f.Db.Set<HandlerReceipt>().CountAsync(x=>x.Handler==nameof(AdjustmentTypeReferenceHandler)));
 }
 static DefaultHttpContext Context(string method,long? version=null){var context=new DefaultHttpContext();context.Request.Method=method;if(version.HasValue)context.Request.Headers.IfMatch=$"\"{version}\"";return context;}
 sealed class Scope:IRequestScope {public Guid TenantId{get;}=Guid.NewGuid();public Guid CompanyId{get;}=Guid.NewGuid();public Guid UserId{get;}=Guid.NewGuid();public bool AllowOverride{get;set;}=true;public bool HasPermission(string permission)=>permission!="finance.itemaccounting.transaction-override" || AllowOverride;}
 sealed class TestOutbox {public Guid Id{get;set;}public string Payload{get;set;}="";}
 sealed class TestDb(DbContextOptions<TestDb> options):DbContext(options){protected override void OnModelCreating(ModelBuilder model){model.AddItemAccountingSetupEntities();model.Entity<TestOutbox>().HasKey(x=>x.Id);}}
 sealed class Store(TestDb db):IModuleStore<FinanceItemAccountingModule>
 {
  public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T row)where T:class=>db.Set<T>().Add(row);public void Remove<T>(T row)where T:class=>db.Set<T>().Remove(row);public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);
  public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Assert.NotNull(db.Database.CurrentTransaction);db.Add(new TestOutbox{Id=message.EventId,Payload=JsonSerializer.Serialize(message,message.GetType())});return Task.CompletedTask;}
  public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){if(db.Database.CurrentTransaction is not null)return await action(ct);await using var transaction=await db.Database.BeginTransactionAsync(ct);try{var result=await action(ct);await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);return result;}catch{await transaction.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}}
 }
 sealed class Fixture:IAsyncDisposable
 {
  public Scope Scope{get;}=new();public DateOnly Date{get;}=new(2026,7,1);public Guid Part{get;}=Guid.NewGuid();public Guid Type{get;}=Guid.NewGuid();public Guid SourceSite{get;}=Guid.NewGuid();public Guid DestSite{get;}=Guid.NewGuid();public Guid SourceWarehouse{get;}=Guid.NewGuid();public Guid DestWarehouse{get;}=Guid.NewGuid();public Guid SourceInventory{get;}=Guid.NewGuid();public Guid DestInventory{get;}=Guid.NewGuid();public Guid Gain{get;}=Guid.NewGuid();public Guid OtherGain{get;}=Guid.NewGuid();public Guid Transit{get;}=Guid.NewGuid();public TestDb Db{get;private set;}=null!;public Store Store{get;private set;}=null!;public AccountingService Accounting{get;private set;}=null!;public AdjustmentPolicyService Policies{get;private set;}=null!;public TransactionPreviewService Previews{get;private set;}=null!;SqliteConnection connection=null!;
  public static async Task<Fixture> Create(){var f=new Fixture();f.connection=new("Data Source=:memory:");await f.connection.OpenAsync();f.Db=new(new DbContextOptionsBuilder<TestDb>().UseSqlite(f.connection).Options);await f.Db.Database.EnsureCreatedAsync();f.Store=new(f.Db);f.Accounting=new(f.Store);f.Policies=new(f.Store,f.Accounting);f.Previews=new(f.Store,f.Accounting);await f.Seed();return f;}
  public ResolutionRequest Adjustment()=>new(){TransactionKind="Adjustment",PartId=Part,SiteId=SourceSite,WarehouseId=SourceWarehouse,EffectiveDate=Date,AdjustmentTypeId=Type,RequiredAdjustmentTypeVersion=1,Value=25,AdjustmentOrigin="Manual"};
  T Row<T>(Guid id)where T:SetupEntity,new()=>new(){Id=id,TenantId=Scope.TenantId,CompanyId=Scope.CompanyId,Version=1,IsActive=true,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow,CreatedBy=Scope.UserId,ModifiedBy=Scope.UserId};
  async Task Seed()
  {
   var company=Row<ScopeProjection>(Scope.CompanyId);company.Kind="Company";Db.Add(company);foreach(var id in new[]{SourceSite,DestSite}){var site=Row<ScopeProjection>(id);site.Kind="Site";site.ParentId=Scope.CompanyId;Db.Add(site);}foreach(var pair in new[]{(SourceWarehouse,SourceSite),(DestWarehouse,DestSite)}){var warehouse=Row<ScopeProjection>(pair.Item1);warehouse.Kind="Warehouse";warehouse.ParentId=pair.Item2;Db.Add(warehouse);}
   var part=Row<PartProjection>(Part);part.IsStocked=true;part.ClassificationKnown=true;Db.Add(part);var currency=Row<CurrencyProjection>(Guid.NewGuid());currency.CompanyId=Guid.Empty;Db.Add(currency);company.CurrencyId=currency.Id;var costing=Row<CostingProjection>(Guid.NewGuid());costing.PartId=Part;costing.PartSourceVersion=1;costing.Method="AverageCosting";costing.Status="Approved";costing.CurrencyId=currency.Id;costing.EffectiveFrom=Date.AddDays(-1);Db.Add(costing);var type=Row<AdjustmentTypeProjection>(Type);type.Code="GAIN";type.Name="Gain";type.Direction="Increase";type.AllowsPositive=true;type.AllowManualAdjustment=true;Db.Add(type);
   var cogs=Guid.NewGuid();foreach(var pair in new[]{(SourceInventory,"InventoryAsset"),(DestInventory,"InventoryAsset"),(Gain,"InventoryAdjustmentGain"),(OtherGain,"InventoryAdjustmentGain"),(Transit,"InventoryInTransit"),(cogs,"CostOfGoodsSold")}){var account=Row<AccountProjection>(pair.Item1);account.IsPostingAllowed=true;account.AllowedRolesJson=JsonSerializer.Serialize(new[]{pair.Item2});Db.Add(account);}
   foreach(var pair in new[]{(SourceWarehouse,SourceInventory),(DestWarehouse,DestInventory)}){var assignment=Row<AccountingAssignment>(Guid.NewGuid());assignment.TargetKind=AssignmentTarget.Warehouse;assignment.TargetId=pair.Item1;assignment.EffectiveFrom=Date.AddDays(-1);assignment.OverridesJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.InventoryAsset,MappingMode.Override,pair.Item2,1)});Db.Add(assignment);}
   var profile=Row<PostingProfile>(Guid.NewGuid());profile.Code="DEFAULT";profile.Name="Defaults";profile.FamilyId=profile.Id;profile.IsReleased=true;profile.MappingsJson=JsonSerializer.Serialize(new[]{new RoleMapping(PostingRole.CostOfGoodsSold,MappingMode.Override,cogs,1),new RoleMapping(PostingRole.InventoryInTransit,MappingMode.Override,Transit,1)});Db.Add(profile);var companyMapping=Row<AccountingAssignment>(Guid.NewGuid());companyMapping.TargetKind=AssignmentTarget.Company;companyMapping.TargetId=Scope.CompanyId;companyMapping.ProfileId=profile.Id;companyMapping.ProfileVersion=1;companyMapping.EffectiveFrom=Date.AddDays(-1);Db.Add(companyMapping);await Db.SaveChangesAsync();
  }
  public async ValueTask DisposeAsync(){await Db.DisposeAsync();await connection.DisposeAsync();}
 }
}
