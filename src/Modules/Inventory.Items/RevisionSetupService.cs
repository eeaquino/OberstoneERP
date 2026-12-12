using Microsoft.AspNetCore.Http;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    internal IQueryable<ItemRevision> Revisions(Guid partId) { Part(partId); return Scoped<ItemRevision>().Where(x=>x.CompanyId==scope.CompanyId&&x.ItemId==partId); }
    internal ItemRevision Revision(Guid partId,Guid id)=>Revisions(partId).SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"RevisionNotFound","Revision not found.");
    internal static RevisionDto RevisionDto(ItemRevision r)=>new(r.Id,r.ItemId,r.Version,r.RevisionCode,r.ChangeDescription,r.Status.ToString(),r.EffectiveFrom,r.EffectiveTo,r.IsDefault,r.ClonedFromRevisionId,r.ApprovedBy,r.ApprovedAt,r.ReleasedAt,r.Notes);
    internal void RevisionApply(ItemRevision r,RevisionSave b)
    {
        Error(r.Status!=RevisionStatus.Draft,"ImmutableRevision","status","Only draft specifications are editable."); var code=Code(b.RevisionCode,"revisionCode"); Error(store.Query<ItemRevision>().Any(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.ItemId==r.ItemId&&x.Id!=r.Id&&x.RevisionCode.ToUpper()==code),"DuplicateRevisionCode","revisionCode","Revision code reserved."); Error(b.EffectiveFrom.HasValue&&b.EffectiveTo.HasValue&&b.EffectiveTo<=b.EffectiveFrom,"InvalidInterval","effectiveTo","End must be after start (exclusive)."); r.RevisionCode=code; r.ChangeDescription=Text(b.Specification,"specification",1000); r.Notes=Text(b.Notes,"notes",2000); r.EffectiveFrom=b.EffectiveFrom; r.EffectiveTo=b.EffectiveTo; r.IsDefault=b.IsDefault;
    }
    internal Task RevisionPublish(ItemRevision r,Item part,CancellationToken ct)=>store.PublishAsync(new RevisionReferenceChangedV1{TenantId=r.TenantId,CompanyId=r.CompanyId,Id=r.Id,Version=r.Version,PartId=part.Id,PartVersion=part.Version,RevisionCode=r.RevisionCode,Status=r.Status.ToString(),Specification=r.ChangeDescription,EffectiveFrom=r.EffectiveFrom,EffectiveTo=r.EffectiveTo,IsDefault=r.IsDefault,ApprovedBy=r.ApprovedBy,ApprovedAt=r.ApprovedAt.HasValue?new DateTimeOffset(DateTime.SpecifyKind(r.ApprovedAt.Value,DateTimeKind.Utc)):null,ClonedFromRevisionId=r.ClonedFromRevisionId,IsActive=r.Status!=RevisionStatus.Obsolete&&!r.IsDeleted},ct);
    public PageResult<RevisionDto> RevisionList(Guid partId,ListRequest b)
    {
        Api.RequirePermission(scope,"Inventory.Items.Read"); var q=Revisions(partId); if(b.Search!=null)q=q.Where(x=>x.RevisionCode.Contains(b.Search)); if(b.Ids!=null){var ids=ParseIds(b.Ids);q=q.Where(x=>ids.Contains(x.Id));} var size=Api.PageSize(b.PageSize);var page=Math.Max(1,b.Page);var rows=q.OrderBy(x=>x.RevisionCode).ThenBy(x=>x.Id).Skip(Api.PageOffset(page,size)).Take(size+1).ToList();return new(rows.Take(size).Select(RevisionDto).ToList(),page,size,rows.Count>size);
    }
    public RevisionDto RevisionGet(Guid partId,Guid id,HttpContext context){Api.RequirePermission(scope,"Inventory.Items.Read");var r=Revision(partId,id);Api.SetEtag(context,r.Version);return RevisionDto(r);}
    public RevisionDto? EffectiveRevision(Guid partId,DateOnly date){Api.RequirePermission(scope,"Inventory.Items.Read");var rows=Revisions(partId).Where(x=>x.Status==RevisionStatus.Released&&x.IsDefault&&x.EffectiveFrom.HasValue&&x.EffectiveFrom<=date&&(!x.EffectiveTo.HasValue||x.EffectiveTo>date)).Take(2).ToList();if(rows.Count>1)throw new ApiException(409,"AmbiguousRevision","Multiple effective defaults.");return rows.Count==0?null:RevisionDto(rows[0]);}
    public Task<RevisionDto> RevisionSave(Guid partId,Guid? id,RevisionSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,id.HasValue?"Inventory.Items.Revision.Edit":"Inventory.Items.Revision.Create");var part=Part(partId); if(part.SetupStatus==PartSetupStatus.Archived)throw new ApiException(409,"Archived","Archived parent."); var r=id.HasValue?Revision(partId,id.Value):New(new ItemRevision{ItemId=partId,CompanyId=scope.CompanyId});Api.RequireVersion(context,id.HasValue?r.Version:part.Version);RevisionApply(r,body);if(id.HasValue)Change(r);else store.Add(r);Change(part);await store.SaveChangesAsync(token);await RevisionPublish(r,part,token);await Publish(part,token);Api.SetEtag(context,r.Version);return RevisionDto(r);
    },ct);
    public Task<RevisionDto> RevisionAction(Guid partId,Guid id,string action,ActionSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
    {
        Api.RequirePermission(scope,"Inventory.Items.Revision."+action);GuardActivationSelection();var part=Part(partId); var r=Revision(partId,id);Api.RequireVersion(context,r.Version);var result=await RevisionActionCore(part,r,action,body,token);Api.SetEtag(context,result.Version);return result;
    },ct);
    internal async Task<RevisionDto> RevisionActionCore(Item part,ItemRevision r,string action,ActionSave body,CancellationToken token,Action? onMutationStarting=null)
    {
        var partId=part.Id;var previous=r.Status;
        if(part.SetupStatus==PartSetupStatus.Archived)throw new ApiException(409,"Archived","Archived parent cannot execute revision transitions.");
        if(action=="Clone") {var copy=New(new ItemRevision{CompanyId=scope.CompanyId,ItemId=partId,ClonedFromRevisionId=r.Id});RevisionApply(copy,new(body.Code??"",r.ChangeDescription,r.EffectiveFrom,r.EffectiveTo,r.IsDefault,r.Notes));onMutationStarting?.Invoke();store.Add(copy);r=copy;}
        else
        {
            RevisionStatus next=action switch {"Submit" when r.Status==RevisionStatus.Draft=>RevisionStatus.InReview,"Approve" when r.Status==RevisionStatus.InReview=>RevisionStatus.Approved,"Reject" when r.Status==RevisionStatus.InReview=>RevisionStatus.Rejected,"ReturnToDraft" when r.Status is RevisionStatus.InReview or RevisionStatus.Approved or RevisionStatus.Rejected=>RevisionStatus.Draft,"Release" when r.Status==RevisionStatus.Approved=>RevisionStatus.Released,"Obsolete" when r.Status==RevisionStatus.Released=>RevisionStatus.Obsolete,_=>throw new ApiException(409,"InvalidTransition","Revision transition is not allowed.")};
            var transitionReason=action is "Reject" or "ReturnToDraft" or "Obsolete"?Text(body.Reason,"reason",500,true):r.TransitionReason;
            if(next==RevisionStatus.Released)
            {
                if(part.ItemType is not (ItemType.Purchased or ItemType.Manufactured or ItemType.Service))throw new ApiException(409,"FeatureNotAvailable","Revision release supports purchased or manufactured parts in this slice.");
                var references=new List<ValidationIssue>();Ref(references,scope.CompanyId,"Company","companyId");Ref(references,part.BaseUomId,"Uom","baseUomId");if(references.Count>0)throw new ApiException(422,references[0].Code,references[0].Message,references[0].Field);
                Error(!Groups.Any(x=>x.Id==part.ItemGroupId&&x.IsActive),"ReferenceNotReady","itemGroupId","Active group required for released revision reference.");
                Error(!r.EffectiveFrom.HasValue,"Required","effectiveFrom","Released revision requires effectivity.");
                if(part.ItemType==ItemType.Manufactured){var methodIssues=ManufacturingIssues(part,r);if(methodIssues.Count>0)throw new ApiException(422,methodIssues[0].Code,methodIssues[0].Message,methodIssues[0].Field);}
                if(r.IsDefault)Error(Revisions(partId).Any(x=>x.Id!=r.Id&&x.Status==RevisionStatus.Released&&x.IsDefault&&(!r.EffectiveTo.HasValue||!x.EffectiveFrom.HasValue||x.EffectiveFrom<r.EffectiveTo)&&(!x.EffectiveTo.HasValue||!r.EffectiveFrom.HasValue||r.EffectiveFrom<x.EffectiveTo)),"OverlappingDefaultRevision","effectiveFrom","Default intervals overlap.");
                onMutationStarting?.Invoke();r.ReleasedBy=scope.UserId;r.ReleasedAt=DateTimeOffset.UtcNow;
            }
            if(next!=RevisionStatus.Released)onMutationStarting?.Invoke();r.TransitionReason=transitionReason;
            if(next==RevisionStatus.Approved){r.ApprovedBy=scope.UserId;r.ApprovedAt=DateTime.UtcNow;} if(next is RevisionStatus.Draft or RevisionStatus.Rejected){r.ApprovedBy=null;r.ApprovedAt=null;} r.Status=next;Change(r);
            var audit=new RevisionTransition{RevisionId=r.Id,FromStatus=previous.ToString(),ToStatus=next.ToString(),Reason=body.Reason};Api.NewEntity(audit,scope);store.Add(audit);
        }
        Change(part);await store.SaveChangesAsync(token);await RevisionPublish(r,part,token);await Publish(part,token);return RevisionDto(r);
    }
}
