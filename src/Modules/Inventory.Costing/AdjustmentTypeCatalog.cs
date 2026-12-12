using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing.Entities;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdjustmentTypeSave(string Code,string Name,string? Description=null,string Direction="Decrease",bool RequiresApproval=true,bool RequiresReason=true,bool AllowPhysicalInventory=true,bool AllowCycleCount=true,bool AllowManualAdjustment=true,int SortOrder=0,bool IsActive=true);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdjustmentTypeWriteRequest { public Guid Id { get; set; } public required AdjustmentTypeSave Values { get; set; } }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdjustmentTypeArchiveRequest { public Guid Id { get; set; } public string Reason { get; set; }=""; }
public sealed class AdjustmentTypeSearch { public Guid Id{get;set;} public string? Search{get;set;} public string? Ids{get;set;} public string? Direction{get;set;} public bool IncludeInactive{get;set;} public int Page{get;set;}=1;public int PageSize{get;set;}=25; }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdjustmentTypeBootstrapRequest { public string? AfterCode{get;set;} public Guid? AfterId{get;set;} public int PageSize{get;set;}=100; }
public sealed record AdjustmentTypeAudit(DateTime CreatedAt,Guid CreatedBy,DateTime? ModifiedAt,Guid? ModifiedBy,DateTime? ArchivedAt,Guid? ArchivedBy,string? ArchiveReason);
public sealed record AdjustmentTypeDto(Guid Id,long Version,AdjustmentTypeSave Values,bool IsArchived,AdjustmentTypeAudit Audit,ReferenceState CompanyReference);
public sealed record AdjustmentTypeOption(Guid Id,long Version,string Code,string Name,string Direction,bool IsSelectable,string? UnavailableReason,ReferenceState SourceReference);
public sealed record AdjustmentTypePublished(Guid Id,long SourceVersion,Guid EventId,bool IsActive,bool IsDeleted);
public sealed record AdjustmentTypeBootstrapResult(IReadOnlyList<AdjustmentTypePublished> Items,string? NextCode,Guid? NextId,bool HasMore);

public sealed class AdjustmentTypeService(IModuleStore<InventoryCostingModule> store,IRequestScope scope)
{
 IQueryable<CostAdjustmentType> Types=>store.Query<CostAdjustmentType>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 void Permission(string action)=>Api.RequirePermission(scope,"Inventory.Costing.AdjustmentTypes."+action);
 CostingCatalogReference? Company()=>store.Query<CostingCatalogReference>().SingleOrDefault(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.Id==scope.CompanyId&&x.Kind=="Company");
 ReferenceState CompanyState(){var company=Company();return new(company==null?"Unknown":company.IsActive?"Observed":"Inactive",company?.Version??0,company?.ObservedAt);}
 void RequireCompany(){if(scope.TenantId==Guid.Empty||scope.CompanyId==Guid.Empty||scope.UserId==Guid.Empty)throw new ApiException(403,"InvalidScope","Authenticated scope required.");var company=Company();if(company==null||!company.IsActive)throw new ApiException(422,"ReferenceNotReady","Active company owner snapshot required.","companyId");}
 CostAdjustmentType Find(Guid id)=>Types.SingleOrDefault(x=>x.Id==id)??throw new ApiException(404,"AdjustmentTypeNotFound","Adjustment type not found in authorized scope.");
 AdjustmentTypeDto Dto(CostAdjustmentType row,ReferenceState? companyReference=null)=>new(row.Id,row.Version,new(row.Code,row.Name,row.Description,row.Direction.ToString(),row.RequiresApproval,row.RequiresReason,row.AllowPhysicalInventory,row.AllowCycleCount,row.AllowManualAdjustment,row.SortOrder,row.IsActive&&!row.IsDeleted),row.IsDeleted,new(row.CreatedAt,row.CreatedBy,row.ModifiedAt,row.ModifiedBy,row.DeletedAt,row.DeletedBy,row.ArchiveReason),companyReference??CompanyState());
 static string Text(string? text,int max,string field,bool required=false){var value=text?.Trim()??"";if(value.Length>max||required&&value.Length==0)throw new ApiException(422,"InvalidLength",$"{field} {(required?"is required and ":"")}has maximum length {max}.",field);return value;}
 static AdjustmentDirection Direction(string value)=>value is "Decrease" or "Increase"?Enum.Parse<AdjustmentDirection>(value):throw new ApiException(422,"InvalidDirection","Direction must be Decrease or Increase.","direction");
 static Guid[] Ids(string text){var values=text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);if(values.Length>100)throw new ApiException(422,"TooManyIds","At most 100 hydration IDs.","ids");return values.Select(x=>Guid.TryParse(x,out var id)?id:throw new ApiException(422,"InvalidId","Invalid hydration ID.","ids")).Distinct().ToArray();}
 void Change(CostAdjustmentType row){if(row.Version<=0||row.Version==long.MaxValue)throw new ApiException(409,"InvalidVersion","Catalog version cannot be advanced.");row.Version++;row.ModifiedAt=DateTime.UtcNow;row.ModifiedBy=scope.UserId;}
 public AdjustmentTypeDto Get(Guid id,HttpContext context){Permission("Read");var row=Find(id);Api.SetEtag(context,row.Version);return Dto(row);}
 public PageResult<AdjustmentTypeDto> List(AdjustmentTypeSearch request)
 {
  Permission("Read");var query=Types;if(request.Ids!=null){var ids=Ids(request.Ids);query=query.Where(x=>ids.Contains(x.Id));}else if(!request.IncludeInactive)query=query.Where(x=>x.IsActive&&!x.IsDeleted);
  if(!string.IsNullOrWhiteSpace(request.Search)){var text=request.Search.Trim();query=query.Where(x=>x.Code.Contains(text)||x.Name.Contains(text));}
  if(!string.IsNullOrWhiteSpace(request.Direction)){var direction=Direction(request.Direction);query=query.Where(x=>x.Direction==direction);}
  var rows=query.OrderBy(x=>x.SortOrder).ThenBy(x=>x.Code).ThenBy(x=>x.Id).Skip(Api.PageOffset(request.Page,request.PageSize)).Take(Api.PageSize(request.PageSize)+1).ToList();var companyState=CompanyState();return Api.Page(rows.Select(x=>Dto(x,companyState)).ToArray(),request.Page,request.PageSize);
 }
 public PageResult<AdjustmentTypeOption> Options(AdjustmentTypeSearch request)
 {
  var page=List(request);var company=Company();return new(page.Items.Select(x=>new AdjustmentTypeOption(x.Id,x.Version,x.Values.Code,x.Values.Name,x.Values.Direction,!x.IsArchived&&x.Values.IsActive&&company is{IsActive:true},x.IsArchived?"Archived":!x.Values.IsActive?"Inactive":company is not{IsActive:true}?"ReferenceNotReady":null,new("Authoritative",x.Version,new DateTimeOffset(DateTime.SpecifyKind(x.Audit.ModifiedAt??x.Audit.CreatedAt,DateTimeKind.Utc))))).ToArray(),page.Page,page.PageSize,page.HasMore);
 }
 public ValidationResult Validate(AdjustmentTypeSave body,Guid? exceptId=null)
 {
  Permission("Read");var issues=new List<ValidationIssue>();var code=Api.NormalizeCode(body.Code);Text(body.Name,200,"name",true);Text(body.Description,500,"description");Direction(body.Direction);
  if(body.SortOrder<0)issues.Add(new("sortOrder","NonnegativeRequired","Sort order must be nonnegative."));
  if(Types.Any(x=>x.Id!=exceptId&&x.Code.Trim().ToUpper()==code))issues.Add(new("code","DuplicateAdjustmentTypeCode","Code is already reserved, including archived identities."));
  if(Company() is not{IsActive:true})issues.Add(new("companyId","ReferenceNotReady","Active company snapshot required."));return new(issues.Count==0,issues);
 }
 public Task<AdjustmentTypeDto> Save(Guid? id,AdjustmentTypeSave body,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
 {
  Permission(id.HasValue?"Edit":"Create");RequireCompany();var row=id.HasValue?Find(id.Value):new CostAdjustmentType{Id=Guid.CreateVersion7(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,CreatedAt=DateTime.UtcNow,CreatedBy=scope.UserId,Version=1};
  if(id.HasValue){Api.RequireVersion(context,row.Version);if(row.IsDeleted)throw new ApiException(409,"ArchivedImmutable","Archived adjustment-type identities cannot be edited or reactivated.");}
  var code=Api.NormalizeCode(body.Code);var name=Text(body.Name,200,"name",true);var description=Text(body.Description,500,"description");var direction=Direction(body.Direction);
  if(body.SortOrder<0)throw new ApiException(422,"NonnegativeRequired","Sort order must be nonnegative.","sortOrder");
  if(Types.Any(x=>x.Id!=row.Id&&x.Code.Trim().ToUpper()==code))throw new ApiException(409,"DuplicateAdjustmentTypeCode","Code is already reserved, including archived identities.","code");
  if(id.HasValue&&row.Direction!=direction&&store.Query<CostAdjustment>().IgnoreQueryFilters().Any(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.CostAdjustmentTypeId==row.Id))throw new ApiException(409,"ReferencedDirectionImmutable","Referenced adjustment type direction requires a new type identity.","direction");
  row.Code=code;row.Name=name;row.Description=description;row.Direction=direction;row.RequiresApproval=body.RequiresApproval;row.RequiresReason=body.RequiresReason;row.AllowPhysicalInventory=body.AllowPhysicalInventory;row.AllowCycleCount=body.AllowCycleCount;row.AllowManualAdjustment=body.AllowManualAdjustment;row.SortOrder=body.SortOrder;row.IsActive=body.IsActive;
  // DefaultOffsetAccountId is intentionally untouched: Finance owns all writable GL mapping authority.
  if(id.HasValue)Change(row);else store.Add(row);await store.SaveChangesAsync(token);await store.PublishAsync(Snapshot(row),token);Api.SetEtag(context,row.Version);return Dto(row);
 },ct);
 public Task<AdjustmentTypeDto> Archive(Guid id,string reason,HttpContext context,CancellationToken ct)=>store.WriteAsync(async token=>
 {
  Permission("Archive");RequireCompany();var row=Find(id);Api.RequireVersion(context,row.Version);if(row.IsDeleted)throw new ApiException(409,"ArchivedImmutable","Type is already archived.");row.ArchiveReason=Text(reason,500,"reason",true);row.IsDeleted=true;row.IsActive=false;row.DeletedAt=DateTime.UtcNow;row.DeletedBy=scope.UserId;Change(row);await store.SaveChangesAsync(token);await store.PublishAsync(Snapshot(row),token);Api.SetEtag(context,row.Version);return Dto(row);
 },ct);
 static CostAdjustmentTypeChangedV1 Snapshot(CostAdjustmentType row)=>new(){TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,Code=row.Code,Name=row.Name,Direction=row.Direction.ToString(),RequiresApproval=row.RequiresApproval,RequiresReason=row.RequiresReason,AllowPhysicalInventory=row.AllowPhysicalInventory,AllowCycleCount=row.AllowCycleCount,AllowManualAdjustment=row.AllowManualAdjustment,SortOrder=row.SortOrder,IsActive=row.IsActive&&!row.IsDeleted,IsDeleted=row.IsDeleted};
 public Task<AdjustmentTypeBootstrapResult> PublishSnapshots(AdjustmentTypeBootstrapRequest request,CancellationToken ct)=>store.WriteAsync(async token=>
 {
  Permission("Bootstrap");RequireCompany();if((request.AfterCode==null)!=(!request.AfterId.HasValue)||request.AfterId==Guid.Empty||request.AfterCode is{} cursor&&(string.IsNullOrWhiteSpace(cursor)||cursor.Length>50))throw new ApiException(422,"InvalidCursor","Cursor requires both afterCode and afterId.");
  var query=Types;if(request.AfterCode!=null){var code=request.AfterCode;var id=request.AfterId!.Value;query=query.Where(x=>string.Compare(x.Code,code)>0||x.Code==code&&x.Id.CompareTo(id)>0);}
  var size=Api.PageSize(request.PageSize);var rows=query.OrderBy(x=>x.Code).ThenBy(x=>x.Id).Take(size+1).ToList();var result=new List<AdjustmentTypePublished>();foreach(var row in rows.Take(size)){if(row.Version<=0)throw new ApiException(409,"InvalidSourceVersion","Catalog snapshot requires a positive source version.");var message=Snapshot(row);await store.PublishAsync(message,token);result.Add(new(row.Id,row.Version,message.EventId,message.IsActive,message.IsDeleted));}await store.SaveChangesAsync(token);var last=rows.Take(size).LastOrDefault();return new AdjustmentTypeBootstrapResult(result,last?.Code,last?.Id,rows.Count>size);
 },ct);
}
