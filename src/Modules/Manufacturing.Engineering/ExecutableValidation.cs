using System.Text.Json;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed partial class EngineeringSetupService
{
 internal void ValidateRoutingDocument(JsonElement document,MethodDefinition d,List<ValidationIssue> issues,List<EvidenceV1> evidence)
 {
  var operations=Property(document,"Operations");if(operations.ValueKind!=JsonValueKind.Array||operations.GetArrayLength()==0){issues.Add(new("Routing","OperationRequired","Released routing must contain full operation snapshots."));return;}
  if(operations.GetArrayLength()>10000){issues.Add(new("Routing","OperationLimit","At most 10000 operations supported."));return;}
  EngineeringReference? Catalog(JsonElement values,string field,string kind,bool required)
  {
   var value=Property(values,field);if(value.ValueKind!=JsonValueKind.String||!Guid.TryParse(value.GetString(),out var id)||id==Guid.Empty){if(required)issues.Add(new("Routing."+field,"ReferenceRequired","Required catalog ID is missing from executable snapshot."));return null;}
   var r=References().SingleOrDefault(x=>x.Id==id&&x.Kind==kind);evidence.Add(new(kind,id,1,r?.SourceVersion??0,r?.ObservedAt));if(r==null||!r.IsActive)issues.Add(new("Routing."+field,"ReferenceNotReady","Current active catalog evidence is required."));else if(kind is "WorkCenter" or "Resource"){var catalog=JsonSerializer.Deserialize<ManufacturingReferenceChangedV1>(r.SnapshotJson)!;if(catalog.SiteId.HasValue&&catalog.SiteId!=d.SiteId)issues.Add(new("Routing."+field,"SiteBindingMismatch","Catalog belongs to another site."));}return r;
  }
  foreach(var operation in operations.EnumerateArray())
  {
   var values=Property(operation,"Values");if(values.ValueKind!=JsonValueKind.Object){issues.Add(new("Routing","OperationSnapshotIncomplete","Operation values are required."));continue;}
   Catalog(values,"WorkCenterId","WorkCenter",true);Catalog(values,"OperationMasterId","OperationMaster",false);Catalog(values,"DefaultResourceId","Resource",false);Catalog(values,"CapabilityId","Capability",false);Catalog(values,"AlternateResourceGroupId","ResourceGroup",false);
   if(Property(values,"DefaultResourceId").ValueKind!=JsonValueKind.String&&Property(values,"CapabilityId").ValueKind!=JsonValueKind.String)issues.Add(new("Routing","ResourceOrCapabilityRequired","Operation requires an explicit resource or capability."));
   foreach(var field in new[]{"SetupTimeHours","RunTimePerUnitHours","FixedRunTimeHours","QueueTimeHours","WaitTimeHours","MoveTimeHours","MinimumTransferQuantity"}){var value=Property(values,field);if(value.ValueKind==JsonValueKind.Number&&value.GetDecimal()<0)issues.Add(new("Routing."+field,"InvalidOperationQuantity","Timing and transfer quantities cannot be negative."));}
   var requirements=Property(operation,"Requirements");if(requirements.ValueKind==JsonValueKind.Array)foreach(var requirement in requirements.EnumerateArray())Catalog(requirement,"CapabilityId","Capability",true);
   
  }
  ValidateSubcontractQuotes(document,d,issues,evidence);
 }
 internal void ValidateBomGraph(Guid root,List<ValidationIssue> issues,List<EvidenceV1> evidence)
 {
  var visited=new HashSet<Guid>();var path=new HashSet<Guid>();var count=0;
  void Visit(Guid id,int depth)
  {
   if(path.Contains(id)){issues.Add(new("Bom","BomCycle","Released subassembly graph contains a cycle."));return;}if(depth>50||++count>1000){issues.Add(new("Bom","ExplosionLimit","Graph validation is bounded at depth 50 and 1000 nodes."));return;}if(!visited.Add(id))return;
   var reference=References().SingleOrDefault(x=>x.Id==id&&x.Kind=="Bom");if(reference==null||!reference.IsActive){issues.Add(new("Bom","ReferenceNotReady","Pinned subassembly BOM snapshot is missing or inactive."));return;}evidence.Add(new("Bom",id,reference.SourceVersion,reference.SourceVersion,reference.ObservedAt));var payload=Property(ReadJson(reference.SnapshotJson),"SnapshotJson");if(payload.ValueKind!=JsonValueKind.String){issues.Add(new("Bom","ReferenceNotReady","Independent subassembly executable release snapshot has not arrived."));return;}
   var snapshot=JsonSerializer.Deserialize<BomSnapshotV1>(payload.GetString()!)!;path.Add(id);foreach(var component in snapshot.Components)if(component.SubAssemblyBomVersionId.HasValue)Visit(component.SubAssemblyBomVersionId.Value,depth+1);path.Remove(id);
  }
  Visit(root,0);
 }
}
