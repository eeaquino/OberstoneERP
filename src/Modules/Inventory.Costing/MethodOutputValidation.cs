using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
namespace OberstoneERP.Modules.Inventory.Costing;
public sealed partial class CostingService
{
 bool MethodOutput(ReleasedCostInput input,BomSnapshotV1 bom,EstimateRequest request,List<ValidationIssue> issues)
 {
  var before=issues.Count;var part=Parts.SingleOrDefault(x=>x.Id==input.PartId);var uom=Refs.SingleOrDefault(x=>x.Id==input.OutputUomId&&x.Kind=="Uom");
  if(input.OutputUomId==Guid.Empty||input.OutputBaseQuantity<=0||input.OutputToPartBaseFactor!=1)issues.Add(new("method.output","OutputEvidenceRequired","Released canonical output UOM, positive base quantity and explicitly validated factor 1 are required; old empty/zero snapshots are not assumed valid."));
  if(part==null||part.BaseUomId!=input.OutputUomId||bom.BaseUomId!=input.OutputUomId)issues.Add(new("method.outputUomId","IncompatibleOutputUom","Method/BOM output must equal current part and cost base UOM; implicit output conversion is unsupported."));
  if(bom.BaseQuantity!=input.OutputBaseQuantity)issues.Add(new("method.outputBaseQuantity","IncompatibleOutputQuantity","Method output quantum must equal the exact immutable BOM output base quantity."));
  if(bom.PartId!=input.PartId)issues.Add(new("method.partId","IncompatibleOutputPart","BOM output belongs to a different part."));
  if(input.OutputUomRequiredVersion<=0||input.OutputUomSourceVersion<input.OutputUomRequiredVersion||uom==null||!uom.IsActive||uom.Version!=input.OutputUomSourceVersion)issues.Add(new("method.outputUomSourceVersion","ReferenceNotReady","Current active local output UOM projection must match the method's exact observed UOM evidence."));
  if(input.PartSourceVersion<=0||input.BomSourceVersion<=0||!input.BomVersionId.HasValue)issues.Add(new("method.sourceVersions","ReferenceNotReady","Exact released part/BOM source versions are required."));
  if(request.Quantity<input.MinimumQuantity||(input.MaximumQuantity.HasValue&&request.Quantity>=input.MaximumQuantity))issues.Add(new("quantity","OutsideMethodApplicability","Requested part-base quantity is outside the released method's [minimum,maximum) applicability."));
  return issues.Count==before;
 }
 // Engineering retains full publisher envelopes. Standalone BOM/routing projections retain the executable document.
 static string? ReleasedDocument(string json,Guid? expectedId,long expectedVersion,string field,List<ValidationIssue> issues)
 {
  try
  {
   using var document=JsonDocument.Parse(json);var root=document.RootElement;
   if(Field(root,"SnapshotJson",out var snapshot))
   {
    if(!expectedId.HasValue||expectedVersion<=0||Identifier(root,"Id")!=expectedId||Number(root,"Version",0)!=expectedVersion){issues.Add(new(field,"SourceVersionMismatch","Frozen publisher envelope does not match the exact released method source ID/version."));return null;}
    if(snapshot.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(snapshot.GetString())){issues.Add(new(field,"ReferenceNotReady","Executable snapshot is missing from frozen publisher envelope."));return null;}
    return snapshot.GetString();
   }
   if(expectedId.HasValue)
   {
    var identity=Identifier(root,"Id");if(Field(root,"Routing",out var routing))identity=Identifier(routing,"Id");
    if(identity!=expectedId||expectedVersion<=0){issues.Add(new(field,"SourceVersionMismatch","Executable source identity does not match the released method pin."));return null;}
   }
   return json;
  }
  catch(JsonException){issues.Add(new(field,"InvalidManufacturingSnapshot","Frozen manufacturing snapshot JSON is invalid."));return null;}
  catch(FormatException){issues.Add(new(field,"InvalidManufacturingSnapshot","Frozen source version is invalid."));return null;}
 }
}
