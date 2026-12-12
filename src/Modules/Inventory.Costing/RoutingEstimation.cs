using System.Text.Json;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Costing;

public sealed partial class CostingService
{
 static EstimateLine EstimateLineValue(EstimateComponent component,EstimateRequest request,List<ValidationIssue> issues)
 {
  decimal quantity=0;decimal? value=null;
  try{quantity=component.Quantity*request.Quantity;if(component.UnitRate.HasValue&&component.CurrencyId==request.CurrencyId)value=quantity*component.UnitRate.Value;}
  catch(OverflowException){issues.Add(new("components","InvalidCost","Estimated quantity/value exceeds decimal range."));}
  return new(component.Bucket,component.PartId,quantity,component.UnitRate,value,component.SourceVersion,component.RateId,component.ObservedAt,component.OperationId,component.RateKind,component.RateTargetKind,component.RateTargetId,component.SubcontractQuote,component.CompanyReference);
 }
 // Exact owner-released document only. This is nominal costing, not a finite-capacity scheduler.
 IReadOnlyList<EstimateComponent> RoutingComponents(string json,EstimateRequest request,List<ValidationIssue> issues,ReleasedCostInput? input=null)
 {
  var result=new List<EstimateComponent>();
  try
  {
   using var document=JsonDocument.Parse(json);var root=document.RootElement;
   if(!Field(root,"Operations",out var operations)||operations.ValueKind!=JsonValueKind.Array){issues.Add(new("routing.operations","InvalidRoutingSnapshot","Released document must contain Operations[].Values."));return result;}
   if(Field(root,"Routing",out var routing)&&Field(routing,"Values",out var header))
   {
    var minimum=Number(header,"MinimumLotSize",0);var maximum=Number(header,"MaximumLotSize",decimal.MaxValue);
    if(request.Quantity<minimum||request.Quantity>maximum)issues.Add(new("quantity","OutsideRoutingApplicability","Quantity is outside released routing lot applicability."));
    var site=Identifier(header,"SiteId");if(site.HasValue&&site!=request.SiteId)issues.Add(new("siteId","IncompatibleRoutingScope","Routing belongs to another site."));
   }
   if(operations.GetArrayLength()>100){issues.Add(new("routing.operations","TooManyOperations","At most 100 nominal operations per estimate."));return result;}
   var operationKeys=operations.EnumerateArray().Select(x=>Identifier(x,"Id")).ToArray();if(operationKeys.Any(x=>!x.HasValue)||operationKeys.Distinct().Count()!=operationKeys.Length){issues.Add(new("routing.operations","InvalidRoutingSnapshot","Unique positive operation identities are required."));return result;}
   ValidateFrozenQuoteTargets(root,operations,issues);
   foreach(var operation in operations.EnumerateArray())
   {
    var operationId=Identifier(operation,"Id");
    if(!operationId.HasValue||!Field(operation,"Values",out var values)){issues.Add(new("routing.operations","InvalidRoutingSnapshot","Operation ID and Values required."));continue;}
    if(Field(values,"TimeBasis",out var basis)&&basis.ValueKind!=JsonValueKind.Null&&Text(basis) is not ("Hours" or "PerUnitHours")){issues.Add(new("routing.operations.timeBasis","UnsupportedTimeBasis","Only canonical fixed/setup hours and hours per unit are supported."));continue;}
    if(Flag(values,"IsSubcontract")){var subcontract=SubcontractComponent(root,operation,values,operationId.Value,request,input,issues);if(subcontract!=null)result.Add(subcontract);continue;}
    if(!Field(values,"SetupTimeHours",out _)||!Field(values,"FixedRunTimeHours",out _)||!Field(values,"RunTimePerUnitHours",out _)){issues.Add(new("routing.operations.times","UnsupportedTimeBasis","Canonical hourly timing evidence required."));continue;}
    var setup=Number(values,"SetupTimeHours");var fixedRun=Number(values,"FixedRunTimeHours");var perUnit=Number(values,"RunTimePerUnitHours");var crew=Number(values,"MinimumCrewSize",1);
    if(setup<0||fixedRun<0||perUnit<0||crew<1||decimal.Truncate(crew)!=crew){issues.Add(new("routing.operations.times","InvalidTiming","Nonnegative hourly times and positive integral crew required."));continue;}
    if(Number(values,"ScrapPercentage",0)!=0)issues.Add(new("routing.operations.scrapPercentage","UnsupportedRoutingScrap","Nominal input quantity does not infer operation scrap-adjusted flow."));
    var hours=setup+fixedRun+perUnit*request.Quantity;
    if(hours==0)continue; // Explicitly zero canonical operating time requires no hourly charge; no invented rate.
    var resource=Identifier(values,"DefaultResourceId");var group=Identifier(values,"AlternateResourceGroupId");var workCenter=Identifier(values,"WorkCenterId");
    group??=FrozenGroup(root,"Resource",resource);group??=FrozenGroup(root,"WorkCenter",workCenter);
    var targets=new List<(string Kind,Guid Id)>();if(resource.HasValue)targets.Add(("Resource",resource.Value));if(group.HasValue)targets.Add(("ResourceGroup",group.Value));if(workCenter.HasValue)targets.Add(("WorkCenter",workCenter.Value));
    if(targets.Count==0)issues.Add(new("routing.operations.target","ReferenceNotReady","Explicit nominal resource/group/work-center target required."));
    foreach(var kind in new[]{"Labor","Machine","Overhead"})
    {
     var rate=Rate(targets,kind,request,issues);var nominalHours=kind=="Labor"?hours*crew:hours;
     result.Add(new(kind=="Labor"?"Labor":"Overhead",null,nominalHours/request.Quantity,rate?.AmountPerHour,request.CurrencyId,rate?.Version??0,rate?.Id,rate?.ObservedAt,operationId,kind,rate?.TargetKind,rate?.TargetId));
    }
   }
  }
  catch(JsonException){issues.Add(new("routing","InvalidRoutingSnapshot","Released routing JSON is invalid."));}
  catch(FormatException){issues.Add(new("routing","InvalidRoutingSnapshot","Released routing scalar is invalid."));}
  catch(OverflowException){issues.Add(new("routing.operations.times","InvalidTiming","Nominal timing/value exceeds supported decimal range."));}
  return result;
 }
 CostingRateReference? Rate(IReadOnlyList<(string Kind,Guid Id)> targets,string kind,EstimateRequest request,List<ValidationIssue> issues)
 {
  foreach(var target in targets)
  {
   var rows=store.Query<CostingRateReference>().Where(x=>x.TenantId==scope.TenantId&&x.CompanyId==scope.CompanyId&&x.Kind=="ManufacturingCostRate"&&x.TargetKind==target.Kind&&x.TargetId==target.Id&&x.RateKind==kind&&x.Status=="Approved"&&x.IsActive&&x.EffectiveFrom<=request.EffectiveDate&&(x.EffectiveTo==null||request.EffectiveDate<x.EffectiveTo)).Take(101).ToList();
   if(rows.Count>100){issues.Add(new("routing.rates","AmbiguousRate","Too many effective rate candidates; reconcile projection evidence."));return null;}
   if(rows.Count==0)continue;
   var matching=rows.Where(x=>x.CurrencyId==request.CurrencyId).Take(2).ToList();
   if(matching.Count==0){issues.Add(new("routing.rates.currencyId","CurrencyMismatch",$"{kind} rate exists at {target.Kind}, but no authoritative FX rate is available."));return null;}
   if(matching.Count>1){issues.Add(new("routing.rates","AmbiguousRate",$"Multiple effective approved {kind} rates at {target.Kind}."));return null;}
   var rate=matching[0];if(rate.Version<=0||rate.AmountPerHour<0){issues.Add(new("routing.rates","ReferenceNotReady","Rate source evidence is invalid."));return null;}return rate;
  }
  issues.Add(new("routing.rates","RateUnavailable",$"No effective approved {kind} rate for the explicit resource, resource group or work center."));return null;
 }
 static Guid? FrozenGroup(JsonElement root,string kind,Guid? target)
 {
  if(!target.HasValue||!Field(root,"OwnerSnapshots",out var snapshots)||snapshots.ValueKind!=JsonValueKind.Array)return null;
  foreach(var snapshot in snapshots.EnumerateArray())if(Field(snapshot,"Kind",out var k)&&Text(k)==kind&&Identifier(snapshot,"SourceId")==target&&Field(snapshot,"Snapshot",out var body))return Identifier(body,"PrimaryResourceGroupId");
  return null;
 }
 static bool Field(JsonElement value,string name,out JsonElement field)
 {
  if(value.ValueKind==JsonValueKind.Object)foreach(var property in value.EnumerateObject())if(string.Equals(property.Name,name,StringComparison.OrdinalIgnoreCase)){field=property.Value;return true;}
  field=default;return false;
 }
 static string Text(JsonElement value)=>value.ValueKind==JsonValueKind.String?value.GetString()??"":value.ToString();
 static Guid? Identifier(JsonElement value,string name)=>Field(value,name,out var field)&&field.ValueKind!=JsonValueKind.Null&&Guid.TryParse(Text(field),out var id)&&id!=Guid.Empty?id:null;
 static decimal Number(JsonElement value,string name,decimal fallback=0)
 {
  if(!Field(value,name,out var field))return fallback;
  if(field.ValueKind==JsonValueKind.Number&&field.TryGetDecimal(out var number))return number;
  throw new FormatException("Decimal timing scalar required.");
 }
 static bool Flag(JsonElement value,string name)=>Field(value,name,out var field)&&field.ValueKind==JsonValueKind.True;
}
