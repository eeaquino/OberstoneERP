using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class ImpactRequest { public Guid Id{get;set;} public int Page{get;set;}=1;public int PageSize{get;set;}=25; }
public sealed record ImpactPart(Guid Id,string Name,long SourceVersion,string ImpactStatus);
public sealed class AccountingImpact(IModuleStore<FinanceItemAccountingModule> store,IRequestScope scope):Endpoint<ImpactRequest,object>
{
 public override void Configure(){Get("/api/v1/finance/posting-profiles/{Id}/affected-parts","/api/v1/finance/posting-groups/{Id}/affected-parts");}
 public override async Task HandleAsync(ImpactRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"finance.item-accounting.read");var profile=HttpContext.Request.Path.Value!.Contains("posting-profiles",StringComparison.Ordinal);
  if(profile){if(!await Dtos.Scope<PostingProfile>(store,scope).AnyAsync(x=>x.Id==r.Id,ct))throw new ApiException(404,"NotFound","Profile not found.");}
  else if(!await Dtos.Scope<PostingGroup>(store,scope).AnyAsync(x=>x.Id==r.Id,ct))throw new ApiException(404,"NotFound","Posting group not found.");
  var assignments=await Dtos.Scope<AccountingAssignment>(store,scope).Where(x=>x.IsActive && (profile?x.ProfileId==r.Id:x.PostingGroupId==r.Id || (x.TargetKind==AssignmentTarget.PostingGroup && x.TargetId==r.Id))).ToListAsync(ct);
  var pgids=assignments.Where(x=>x.TargetKind==AssignmentTarget.PostingGroup).Select(x=>x.TargetId).ToArray();
  assignments.AddRange(await Dtos.Scope<AccountingAssignment>(store,scope).Where(x=>x.IsActive && x.PostingGroupId.HasValue && pgids.Contains(x.PostingGroupId.Value)).ToListAsync(ct));
  var partIds=assignments.Where(x=>x.TargetKind==AssignmentTarget.Part).Select(x=>x.TargetId).ToArray();var families=assignments.Where(x=>x.TargetKind==AssignmentTarget.ProductFamily).Select(x=>x.TargetId).ToArray();var groups=assignments.Where(x=>x.TargetKind==AssignmentTarget.ItemGroup).Select(x=>x.TargetId).ToHashSet();
  // Own classification projection only. Descendant traversal is bounded and cyclic classifications remain potential impact, not ready evidence.
  var frontier=groups.ToArray();for(var depth=0;frontier.Length>0;depth++){if(depth>=128)throw new ApiException(422,"HierarchyTooDeep","Hierarchy impact exceeds supported depth.");var children=await Dtos.Scope<GroupProjection>(store,scope).Where(x=>x.ParentId.HasValue && frontier.Contains(x.ParentId.Value)).Select(x=>x.Id).ToListAsync(ct);frontier=children.Where(x=>groups.Add(x)).ToArray();}
  var groupIds=groups.ToArray();var companyWide=assignments.Any(x=>x.TargetKind is AssignmentTarget.Company or AssignmentTarget.Warehouse);
  var q=Dtos.Scope<PartProjection>(store,scope).Where(x=>companyWide || partIds.Contains(x.Id) || (x.FamilyId.HasValue && families.Contains(x.FamilyId.Value)) || (x.GroupId.HasValue && groupIds.Contains(x.GroupId.Value)));
  var rows=await q.OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).Select(x=>new ImpactPart(x.Id,x.Name,x.Version,"PotentiallyAffected; resolve for date/site/warehouse to determine effective changes")).ToListAsync(ct);
  await Send.OkAsync(Api.Page(rows,r.Page,r.PageSize),ct);
 }
}
