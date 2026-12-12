using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Modules.Finance.Controlling.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Controlling;
public sealed class DimensionWriteRequest
{
 public Guid Id{get;set;}
 public string Code{get;set;}="";
 public string Name{get;set;}="";
 public string? Description{get;set;}
 public Guid? SiteId{get;set;}
 public Guid? ParentId{get;set;}
 public Guid? CurrencyId{get;set;}
 public Guid? ResponsibleCostCenterId{get;set;}
 public Guid? SettlementCostCenterId{get;set;}
 public DateOnly? EffectiveFrom{get;set;}
 public DateOnly? EffectiveTo{get;set;}
 public bool IsActive{get;set;}=true;
 public bool AllowPosting{get;set;}=true;
 public CostCenterType CostCenterType{get;set;}
 public InternalOrderType OrderType{get;set;}
}
public sealed class DimensionRow
{
 public Guid Id{get;set;} public long Version{get;set;} public string Code{get;set;}="";public string Name{get;set;}="";public string? Description{get;set;}
 public Guid? SiteId{get;set;}public Guid? ParentId{get;set;}public Guid? CurrencyId{get;set;}public Guid? ResponsibleCostCenterId{get;set;}public Guid? SettlementCostCenterId{get;set;}
 public bool IsActive{get;set;}public bool IsDeleted{get;set;}public bool AllowPosting{get;set;}public DateTime? From{get;set;}public DateTime? To{get;set;}
 public DateTime CreatedAt{get;set;}public Guid CreatedBy{get;set;}public DateTime? ModifiedAt{get;set;}public Guid? ModifiedBy{get;set;}
 public int Type{get;set;}
}
public sealed class DimensionService(IModuleStore<FinanceControllingModule> store,IRequestScope scope,IProjectionExecutionContext? execution=null)
{
 public static string Kind(string resource)=>resource switch{"cost-centers"=>"CostCenter","profit-centers"=>"ProfitCenter","internal-orders"=>"InternalOrder",_=>throw new ApiException(404,"NotFound","Unknown dimension resource.")};
 public IQueryable<CostCenter> Costs=>store.Query<CostCenter>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 public IQueryable<ProfitCenter> Profits=>store.Query<ProfitCenter>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 public IQueryable<InternalOrder> Orders=>store.Query<InternalOrder>().IgnoreQueryFilters().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId);
 public IQueryable<DimensionRow> Rows(string kind)=>kind switch
 {
  "CostCenter"=>Costs.Select(x=>new DimensionRow{Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,Description=x.Description,SiteId=x.SiteId,ParentId=x.ParentCostCenterId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,From=x.ValidFrom,To=x.ValidTo,CreatedAt=x.CreatedAt,CreatedBy=x.CreatedBy,ModifiedAt=x.ModifiedAt,ModifiedBy=x.ModifiedBy,Type=(int)x.CostCenterType}),
  "ProfitCenter"=>Profits.Select(x=>new DimensionRow{Id=x.Id,Version=x.Version,Code=x.Code,Name=x.Name,Description=x.Description,SiteId=x.SiteId,ParentId=x.ParentProfitCenterId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,From=x.ValidFrom,To=x.ValidTo,CreatedAt=x.CreatedAt,CreatedBy=x.CreatedBy,ModifiedAt=x.ModifiedAt,ModifiedBy=x.ModifiedBy}),
  "InternalOrder"=>Orders.Select(x=>new DimensionRow{Id=x.Id,Version=x.Version,Code=x.OrderNumber,Name=x.Name,Description=x.Description,SiteId=x.SiteId,CurrencyId=x.CurrencyId,ResponsibleCostCenterId=x.ResponsibleCostCenterId,SettlementCostCenterId=x.SettlementCostCenterId,IsActive=x.IsActive,IsDeleted=x.IsDeleted,AllowPosting=x.AllowPosting,From=x.PlannedStartDate,To=x.PlannedEndDate,CreatedAt=x.CreatedAt,CreatedBy=x.CreatedBy,ModifiedAt=x.ModifiedAt,ModifiedBy=x.ModifiedBy,Type=(int)x.OrderType}),
  _=>throw new ApiException(404,"NotFound","Unknown dimension kind.")
 };
 public async Task<ReferenceState> ReferenceAsync(string kind,Guid id,CancellationToken ct)
 {
  var generation=ControllingProjectionScope.ReadGeneration(execution,scope.TenantId,scope.CompanyId);
  var row=await store.Query<ControllingReference>().SingleOrDefaultAsync(x=>(!generation.HasValue || x.GenerationId==generation)&&x.TenantId==scope.TenantId&&x.CompanyId==(kind=="Currency"?Guid.Empty:scope.CompanyId)&&x.Kind==kind&&x.Id==id,ct);
  return row is null?new("Unknown",0,null):new(row.IsActive&&!row.IsDeleted?"Ready":"Inactive",row.Version,row.ObservedAt);
 }
 public async Task<ValidationResult> ValidateAsync(string kind,DimensionWriteRequest r,CancellationToken ct)
 {
  var issues=new List<ValidationIssue>();
  void Issue(string field,string code,string message)=>issues.Add(new(field,code,message));
  if(string.IsNullOrWhiteSpace(r.Code)||r.Code.Trim().Length>50)Issue("Code","InvalidCode","Code is required, at most 50 characters.");
  if(string.IsNullOrWhiteSpace(r.Name)||r.Name.Trim().Length>200)Issue("Name","InvalidName","Name is required, at most 200 characters.");
  if(r.Description?.Length>500)Issue("Description","TooLong","At most 500 characters.");
  if(r.EffectiveFrom.HasValue&&r.EffectiveTo.HasValue&&r.EffectiveTo<=r.EffectiveFrom)Issue("EffectiveTo","InvalidEffectivity","End must follow start; intervals are [from,to).");
  if((await ReferenceAsync("Company",scope.CompanyId,ct)).Status!="Ready")Issue("CompanyId","ReferenceNotReady","Company owner evidence is missing or inactive.");
  if(r.SiteId.HasValue&&(await ReferenceAsync("Site",r.SiteId.Value,ct)).Status!="Ready")Issue("SiteId","ReferenceNotReady","Site owner evidence is missing, inactive or outside company.");
  var normalized=r.Code?.Trim().ToUpperInvariant();if(await Rows(kind).AnyAsync(x=>x.Id!=r.Id&&x.Code==normalized,ct))Issue("Code","DuplicateCode","Code is reserved, including archived identities.");
  if(kind=="InternalOrder")
  {
   if(r.ParentId.HasValue)Issue("ParentId","UnsupportedField","Internal orders have no hierarchy.");
   if(!Enum.IsDefined(r.OrderType))Issue("OrderType","InvalidEnum","Unknown order type.");
   if(!r.CurrencyId.HasValue||(await ReferenceAsync("Currency",r.CurrencyId.Value,ct)).Status!="Ready")Issue("CurrencyId","ReferenceNotReady","Active tenant currency evidence is required.");
   foreach(var pair in new[]{("ResponsibleCostCenterId",r.ResponsibleCostCenterId),("SettlementCostCenterId",r.SettlementCostCenterId)})if(pair.Item2.HasValue)
   {
    var center=await Rows("CostCenter").SingleOrDefaultAsync(x=>x.Id==pair.Item2,ct);
    if(center is null||!ParentEligible(center,r))Issue(pair.Item1,"InvalidCostCenter","An active scoped cost center covering this site and effectivity is required.");
   }
  }
  else
  {
   if(r.CurrencyId.HasValue||r.ResponsibleCostCenterId.HasValue||r.SettlementCostCenterId.HasValue)Issue("CurrencyId","UnsupportedField","Order-only fields cannot be set on centers.");
   if(kind=="CostCenter"&&!Enum.IsDefined(r.CostCenterType))Issue("CostCenterType","InvalidEnum","Unknown cost center type.");
   var visited=new HashSet<Guid>();if(r.Id!=Guid.Empty)visited.Add(r.Id);var parent=r.ParentId;var depth=0;
   while(parent.HasValue)
   {
    if(!visited.Add(parent.Value)){Issue("ParentId","HierarchyCycle","Hierarchy cannot contain cycles.");break;}
    if(++depth>100){Issue("ParentId","HierarchyTooDeep","Maximum hierarchy depth is 100.");break;}
    var p=await Rows(kind).SingleOrDefaultAsync(x=>x.Id==parent.Value,ct);
    if(p is null||!ParentEligible(p,r)){Issue("ParentId","InvalidParent","Active same-owner scoped parent covering site and effectivity is required.");break;}parent=p.ParentId;
   }
   if(kind=="CostCenter"&&r.Id!=Guid.Empty)
   {
    var orders=await Rows("InternalOrder").Where(x=>!x.IsDeleted&&(x.ResponsibleCostCenterId==r.Id||x.SettlementCostCenterId==r.Id)).ToListAsync(ct);
    foreach(var order in orders)if(!r.IsActive||!r.AllowPosting||(r.SiteId.HasValue&&r.SiteId!=order.SiteId)||(r.EffectiveFrom.HasValue&&(!order.From.HasValue||order.From<r.EffectiveFrom.Value.ToDateTime(TimeOnly.MinValue)))||(r.EffectiveTo.HasValue&&(!order.To.HasValue||order.To>r.EffectiveTo.Value.ToDateTime(TimeOnly.MinValue)))){Issue("IsActive","ReferencedDimension","Change would invalidate a referencing internal order.");break;}
   }
   if(r.Id!=Guid.Empty)
   {
    var children=await Rows(kind).Where(x=>x.ParentId==r.Id&&!x.IsDeleted).ToListAsync(ct);
    foreach(var c in children)if(!r.IsActive|| (r.SiteId.HasValue&&r.SiteId!=c.SiteId) || (r.EffectiveFrom.HasValue&&(!c.From.HasValue||c.From<r.EffectiveFrom.Value.ToDateTime(TimeOnly.MinValue))) || (r.EffectiveTo.HasValue&&(!c.To.HasValue||c.To>r.EffectiveTo.Value.ToDateTime(TimeOnly.MinValue)))){Issue("ParentId","DependentChildren","Change would invalidate child eligibility.");break;}
   }
  }
  return new(issues.Count==0,issues);
 }
 private static bool ParentEligible(DimensionRow p,DimensionWriteRequest r)=>p.IsActive&&!p.IsDeleted&&(!p.SiteId.HasValue||p.SiteId==r.SiteId)&&(!p.From.HasValue||(r.EffectiveFrom.HasValue&&p.From<=r.EffectiveFrom.Value.ToDateTime(TimeOnly.MinValue)))&&(!p.To.HasValue||(r.EffectiveTo.HasValue&&p.To>=r.EffectiveTo.Value.ToDateTime(TimeOnly.MinValue)));
 public async Task<object> DtoAsync(string kind,DimensionRow row,DateOnly? date,CancellationToken ct)
 {
  var request=new DimensionWriteRequest{Id=row.Id,Code=row.Code,Name=row.Name,Description=row.Description,SiteId=row.SiteId,ParentId=row.ParentId,CurrencyId=row.CurrencyId,ResponsibleCostCenterId=row.ResponsibleCostCenterId,SettlementCostCenterId=row.SettlementCostCenterId,EffectiveFrom=Date(row.From),EffectiveTo=Date(row.To),IsActive=row.IsActive};
  var validation=await ValidateAsync(kind,request,ct);var businessDate=date??DateOnly.FromDateTime(DateTime.UtcNow);var eligible=row.IsActive&&!row.IsDeleted&&row.AllowPosting&&validation.IsReady&&(!request.EffectiveFrom.HasValue||request.EffectiveFrom<=businessDate)&&(!request.EffectiveTo.HasValue||businessDate<request.EffectiveTo);
  return new{row.Id,row.Version,Kind=kind,row.Code,row.Name,row.Description,row.SiteId,row.ParentId,row.CurrencyId,row.ResponsibleCostCenterId,row.SettlementCostCenterId,row.IsActive,row.IsDeleted,row.AllowPosting,EffectiveFrom=request.EffectiveFrom,EffectiveTo=request.EffectiveTo,row.Type,Selectable=eligible,Validation=validation,CompanyReference=await ReferenceAsync("Company",scope.CompanyId,ct),SiteReference=row.SiteId.HasValue?await ReferenceAsync("Site",row.SiteId.Value,ct):null,CurrencyReference=row.CurrencyId.HasValue?await ReferenceAsync("Currency",row.CurrencyId.Value,ct):null,Audit=new{row.CreatedAt,row.CreatedBy,row.ModifiedAt,row.ModifiedBy},AllowedActions=new{Update=scope.HasPermission("finance.dimensions.update")&&!row.IsDeleted,Archive=scope.HasPermission("finance.dimensions.archive")&&!row.IsDeleted}};
 }
 public static DateOnly? Date(DateTime? value)=>value.HasValue?DateOnly.FromDateTime(value.Value):null;
 public async Task<DimensionRow> WriteAsync(string kind,DimensionWriteRequest r,string method,HttpContext context,CancellationToken ct)
 {
  var create=method=="POST";var archive=method=="DELETE";Api.RequirePermission(scope,create?"finance.dimensions.create":archive?"finance.dimensions.archive":"finance.dimensions.update");
  if(scope.TenantId==Guid.Empty||scope.CompanyId==Guid.Empty||scope.UserId==Guid.Empty)throw new ApiException(403,"InvalidScope","Authenticated scope and actor required.");
  return await store.WriteAsync(async token=>
  {
   BaseEntity entity=kind switch
   {
    "CostCenter"=>create?new CostCenter{CompanyId=scope.CompanyId}:await Costs.SingleOrDefaultAsync(x=>x.Id==r.Id&&!x.IsDeleted,token)??throw Missing(),
    "ProfitCenter"=>create?new ProfitCenter{CompanyId=scope.CompanyId}:await Profits.SingleOrDefaultAsync(x=>x.Id==r.Id&&!x.IsDeleted,token)??throw Missing(),
    "InternalOrder"=>create?new InternalOrder{CompanyId=scope.CompanyId}:await Orders.SingleOrDefaultAsync(x=>x.Id==r.Id&&!x.IsDeleted,token)??throw Missing(),_=>throw Missing()
   };
   if(!create)Api.RequireVersion(context,entity.Version);
   // Only the route identity is authoritative; creation never accepts a caller-selected identity.
   r.Id=create?Guid.Empty:entity.Id;
   if(archive)
   {
    if(kind!="InternalOrder"&&await Rows(kind).AnyAsync(x=>x.ParentId==entity.Id&&!x.IsDeleted,token))throw new ApiException(409,"DependentChildren","Reparent or archive children first.");
    if(kind=="CostCenter"&&await Orders.AnyAsync(x=>!x.IsDeleted&&(x.ResponsibleCostCenterId==entity.Id||x.SettlementCostCenterId==entity.Id),token))throw new ApiException(409,"ReferencedDimension","Internal orders still reference this cost center.");
    entity.IsDeleted=true;entity.DeletedAt=DateTime.UtcNow;entity.DeletedBy=scope.UserId;
   }
   else
   {
    var validation=await ValidateAsync(kind,r,token);if(!validation.IsReady){var issue=validation.Issues[0];throw new ApiException(issue.Code=="DuplicateCode"?409:422,issue.Code,issue.Message,issue.Field);}
   }
   if(create){entity.Id=Guid.CreateVersion7();entity.TenantId=scope.TenantId;entity.CreatedAt=DateTime.UtcNow;entity.CreatedBy=scope.UserId;entity.Version=1;}else entity.Version=checked(entity.Version+1);
   entity.ModifiedAt=DateTime.UtcNow;entity.ModifiedBy=scope.UserId;
   var code=archive?null:Api.NormalizeCode(r.Code);var name=(r.Name??"").Trim();var from=r.EffectiveFrom?.ToDateTime(TimeOnly.MinValue);var to=r.EffectiveTo?.ToDateTime(TimeOnly.MinValue);
   switch(entity)
   {
    case CostCenter x:
     if(archive)x.IsActive=false;else{x.Code=code!;x.Name=name;x.Description=r.Description;x.SiteId=r.SiteId;x.ParentCostCenterId=r.ParentId;x.ValidFrom=from;x.ValidTo=to;x.IsActive=r.IsActive;x.AllowPosting=r.AllowPosting;x.CostCenterType=r.CostCenterType;}
     if(create)store.Add(x);break;
    case ProfitCenter x:
     if(archive)x.IsActive=false;else{x.Code=code!;x.Name=name;x.Description=r.Description;x.SiteId=r.SiteId;x.ParentProfitCenterId=r.ParentId;x.ValidFrom=from;x.ValidTo=to;x.IsActive=r.IsActive;x.AllowPosting=r.AllowPosting;}
     if(create)store.Add(x);break;
    case InternalOrder x:
     if(archive)x.IsActive=false;else{x.OrderNumber=code!;x.Name=name;x.Description=r.Description;x.SiteId=r.SiteId;x.CurrencyId=r.CurrencyId!.Value;x.ResponsibleCostCenterId=r.ResponsibleCostCenterId;x.SettlementCostCenterId=r.SettlementCostCenterId;x.PlannedStartDate=from;x.PlannedEndDate=to;x.IsActive=r.IsActive;x.AllowPosting=r.AllowPosting;x.OrderType=r.OrderType;}
     if(create)store.Add(x);break;
   }
   await store.SaveChangesAsync(token);
   var saved=await Rows(kind).SingleAsync(x=>x.Id==entity.Id,token);await PublishAsync(kind,saved,token);return saved;
  },ct);
 }
 public Task PublishAsync(string kind,DimensionRow row,CancellationToken ct)=>DimensionPublisher.Publish(store,scope.TenantId,scope.CompanyId,kind,row,ct,generation:ControllingProjectionScope.ReadGeneration(execution,scope.TenantId,scope.CompanyId));
 private static ApiException Missing()=>new(404,"NotFound","Dimension not found.");
}
