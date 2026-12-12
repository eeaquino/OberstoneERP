using System.Globalization;
using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing;
public sealed partial class CostingService
{
 EstimateComponent? SubcontractComponent(JsonElement root,JsonElement operation,JsonElement values,Guid operationId,EstimateRequest request,ReleasedCostInput? input,List<ValidationIssue> issues)
 {
  if(!Field(root,"SubcontractQuotes",out var quotes)||quotes.ValueKind!=JsonValueKind.Array){issues.Add(new("routing.subcontractQuotes","SubcontractQuoteUnavailable","Exactly one frozen approved UnitService quote per selected operation is required."));return null;}
  if(quotes.GetArrayLength()>100){issues.Add(new("routing.subcontractQuotes","AmbiguousSubcontractQuote","Frozen quote array exceeds the bounded operation limit."));return null;}
  var selected=quotes.EnumerateArray().Where(x=>Identifier(x,"OperationId")==operationId).Take(2).ToArray();
  if(selected.Length!=1){issues.Add(new("routing.subcontractQuotes",selected.Length==0?"SubcontractQuoteUnavailable":"AmbiguousSubcontractQuote","Exactly one frozen quote must match the selected subcontract operation."));return null;}
  var raw=selected[0];var before=issues.Count;
  if(!Field(raw,"UnitPrice",out var price)||price.ValueKind!=JsonValueKind.Number||!price.TryGetDecimal(out _))issues.Add(new("routing.subcontractQuotes.unitPrice","QuotePriceRequired","An explicit nonnegative frozen unit price is required; missing price is not zero."));
  if(!Date(raw,"EffectiveFrom",out _)||!Field(raw,"EffectiveTo",out _))issues.Add(new("routing.subcontractQuotes.effectiveFrom","QuoteEffectivityRequired","Explicit frozen quote dates, including nullable end, are required."));
  RoutingSubcontractQuoteV1? quote;
  try{quote=raw.Deserialize<RoutingSubcontractQuoteV1>(new JsonSerializerOptions{PropertyNameCaseInsensitive=true});}catch(JsonException){issues.Add(new("routing.subcontractQuotes","InvalidSubcontractQuote","Frozen quote scalar document is malformed."));return null;}
  if(quote==null)return null;
  var stableId=Identifier(operation,"StableOperationId");var serviceId=Identifier(values,"SupplierServiceId");var supplierVersion=Number(values,"RequiredSupplierVersion",0);var serviceVersion=Number(values,"RequiredServiceVersion",0);var perOutput=Number(values,"ServiceQuantityPerOutputUnits",0);
  if(!stableId.HasValue||quote.StableOperationId!=stableId||quote.OperationId!=operationId||!serviceId.HasValue||quote.SupplierServiceId!=serviceId||quote.SupplierId==Guid.Empty||quote.SupplierVersion<=0||quote.ServiceVersion<=0||supplierVersion<=0||serviceVersion<=0||quote.SupplierVersion!=supplierVersion||quote.ServiceVersion!=serviceVersion)issues.Add(new("routing.subcontractQuotes.sourceVersions","SubcontractSourceMismatch","Operation/stable operation, selected supplier service and exact positive supplier/service versions must match the frozen quote."));
  if(quote.ServiceQuantityPerOutputUnits<=0||perOutput<=0||quote.ServiceQuantityPerOutputUnits!=perOutput||quote.UnitPrice<0||quote.PricingBasis!="UnitService")issues.Add(new("routing.subcontractQuotes.pricingBasis","InvalidSubcontractPricing","Positive exact service quantity/output and explicit nonnegative UnitService price required."));
  if(string.IsNullOrWhiteSpace(quote.SupplierCode)||string.IsNullOrWhiteSpace(quote.ServiceCode))issues.Add(new("routing.subcontractQuotes.sourceCodes","SubcontractSourceMismatch","Frozen supplier and service identity labels required."));
  var part=Parts.SingleOrDefault(x=>x.Id==request.PartId);var uom=Refs.SingleOrDefault(x=>x.Id==quote.ServiceUomId&&x.Kind=="Uom");
  if(quote.ServiceUomId==Guid.Empty||part==null||part.BaseUomId!=quote.ServiceUomId||uom is not{IsActive:true}||input is{Kind:"Method"}&&(input.OutputUomId!=quote.ServiceUomId||input.OutputToPartBaseFactor!=1))issues.Add(new("routing.subcontractQuotes.serviceUomId","SubcontractUomMismatch","Service UOM must directly equal current part/method canonical base UOM with factor 1; no conversion is inferred."));
  var company=Refs.SingleOrDefault(x=>x.Id==scope.CompanyId&&x.CompanyId==scope.CompanyId&&x.Kind=="Company");
  if(company is not{IsActive:true}||company.Version<=0||!company.CurrencyId.HasValue||company.CurrencyId==Guid.Empty)issues.Add(new("routing.subcontractQuotes.currencyId","ReferenceNotReady","Active owner company base-currency evidence required; no policy/legacy currency is inferred."));
  else if(quote.CurrencyId==Guid.Empty||quote.CurrencyId!=request.CurrencyId||quote.CurrencyId!=company.CurrencyId)issues.Add(new("routing.subcontractQuotes.currencyId","SubcontractCurrencyMismatch","Frozen quote and requested currency must equal company base currency; FX is not inferred."));
  if(!Field(root,"Routing",out var routing)||!Field(routing,"Values",out var header)||!Date(header,"EffectiveFrom",out var from)||!Field(header,"EffectiveTo",out var end))issues.Add(new("routing.effectiveFrom","QuoteEffectivityRequired","Exact frozen routing effective interval is required for service pricing."));
  else
  {
   if(Identifier(header,"PartId")!=request.PartId)issues.Add(new("routing.partId","SubcontractSourceMismatch","Frozen routing output part must match the selected cost-estimate part."));
   DateOnly? to=null;if(end.ValueKind!=JsonValueKind.Null){if(Date(header,"EffectiveTo",out var parsed))to=parsed;else issues.Add(new("routing.effectiveTo","QuoteEffectivityRequired","Routing end date is invalid."));}
   if(request.EffectiveDate<from||to.HasValue&&request.EffectiveDate>=to)issues.Add(new("routing.effectiveFrom","SubcontractQuoteEffectivity","Frozen routing is not effective on the estimate date."));
   if(quote.EffectiveFrom>from||quote.EffectiveTo.HasValue&&(!to.HasValue||to>quote.EffectiveTo)||to<=from)issues.Add(new("routing.subcontractQuotes.effectiveFrom","SubcontractQuoteEffectivity","Frozen quote must cover the complete routing effective interval."));
  }
  if(quote.EffectiveTo<=quote.EffectiveFrom||quote.EffectiveFrom>request.EffectiveDate||quote.EffectiveTo.HasValue&&request.EffectiveDate>=quote.EffectiveTo)issues.Add(new("routing.subcontractQuotes.effectiveFrom","SubcontractQuoteEffectivity","Frozen quote is not effective on the requested date."));
  if(input!=null&&(quote.EffectiveFrom>input.EffectiveFrom||quote.EffectiveTo.HasValue&&(!input.EffectiveTo.HasValue||input.EffectiveTo>quote.EffectiveTo)))issues.Add(new("routing.subcontractQuotes.effectiveTo","SubcontractQuoteEffectivity","Frozen quote must also cover the entire released method/input interval."));
  if(issues.Count!=before)return null;
  return new("Subcontract",null,quote.ServiceQuantityPerOutputUnits,quote.UnitPrice,quote.CurrencyId,quote.ServiceVersion,null,null,quote.OperationId,"UnitService","SupplierService",quote.SupplierServiceId,quote,new("Observed",company!.Version,company.ObservedAt));
 }
 static void ValidateFrozenQuoteTargets(JsonElement root,JsonElement operations,List<ValidationIssue> issues)
 {
  if(!Field(root,"SubcontractQuotes",out var quotes))return;
  if(quotes.ValueKind!=JsonValueKind.Array||quotes.GetArrayLength()>100){issues.Add(new("routing.subcontractQuotes","InvalidSubcontractQuote","Frozen quote document must be a bounded array."));return;}
  var ids=operations.EnumerateArray().Where(x=>Field(x,"Values",out var values)&&Flag(values,"IsSubcontract")).Select(x=>Identifier(x,"Id")).Where(x=>x.HasValue).ToHashSet();
  if(quotes.EnumerateArray().Any(x=>!Identifier(x,"OperationId").HasValue||!ids.Contains(Identifier(x,"OperationId"))))issues.Add(new("routing.subcontractQuotes.operationId","SubcontractSourceMismatch","Frozen quote targets an absent/non-subcontract operation."));
 }
 static bool Date(JsonElement value,string name,out DateOnly date)
 {
  date=default;return Field(value,name,out var field)&&field.ValueKind==JsonValueKind.String&&DateOnly.TryParseExact(field.GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
 }
}
