using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;

namespace OberstoneERP.Modules.Inventory.Costing;

// Additional immutable-source validation for a trusted sealed replacement only.
// Legacy live/increasing-event behavior and estimation guards remain unchanged.
internal static class CostingFrozenReleaseGuard
{
 static readonly JsonSerializerOptions JsonOptions=new(){PropertyNameCaseInsensitive=true};
 internal static void Validate(IIntegrationEvent actualMessage)
 {
  try
  {
   switch(actualMessage)
   {
    case BomVersionReleasedV1 m:
    {
     var bom=Bom(m.SnapshotJson,m.Id,m.Version,m.PartId,m.TenantId,m.CompanyId);
     Require(bom.BomFamilyId==m.BomFamilyId&&bom.PartRevisionId==m.PartRevisionId&&bom.SiteId==m.SiteId&&bom.VersionLabel==m.VersionLabel&&bom.EffectiveFrom==m.EffectiveFrom&&bom.EffectiveTo==m.EffectiveTo);
     Require(m.SourceVersions is not null&&m.SourceVersions.Count<=10000&&m.SourceVersions.All(x=>x.Id!=Guid.Empty&&x.Version>0));break;
    }
    case RoutingVersionReleasedV1 m:
     Require(m.PartId!=Guid.Empty&&m.RoutingFamilyId!=Guid.Empty&&m.SiteId!=Guid.Empty&&m.RevisionId!=Guid.Empty&&(!m.EffectiveTo.HasValue||m.EffectiveTo>m.EffectiveFrom));
     Routing(m.SnapshotJson,m.Id,m.Version,m.PartId,m.TenantId,m.CompanyId);
     Require(m.SourceEvidence is not null&&m.SourceEvidence.Count<=10000&&m.SourceEvidence.All(x=>x.Id!=Guid.Empty&&x.Version>0));break;
    case ManufacturingMethodReleasedV1 m:
    {
     Require(m.PartId!=Guid.Empty&&m.PartSourceVersion>0&&m.BomVersionId!=Guid.Empty&&m.BomSourceVersion>0&&m.OutputUomId!=Guid.Empty&&m.OutputBaseQuantity>0&&m.OutputToPartBaseFactor==1&&m.MinimumQuantity>=0&&(!m.MaximumQuantity.HasValue||m.MaximumQuantity>m.MinimumQuantity)&&(!m.EffectiveTo.HasValue||m.EffectiveTo>m.EffectiveFrom));
     var bom=Bom(m.BomSnapshotJson,m.BomVersionId,m.BomSourceVersion,m.PartId,m.TenantId,m.CompanyId);
     Require(bom.BaseUomId==m.OutputUomId&&bom.BaseQuantity==m.OutputBaseQuantity&&bom.EffectiveFrom<=m.EffectiveFrom&&(!bom.EffectiveTo.HasValue||m.EffectiveTo.HasValue&&m.EffectiveTo<=bom.EffectiveTo));
     Require(m.Evidence is not null&&m.Evidence.Length<=10000);
     var evidence=m.Evidence!.Where(x=>x.Kind=="Uom"&&x.Id==m.OutputUomId).ToArray();
     Require(evidence.Length>0&&evidence.All(x=>x.ExpectedVersion>0&&x.ObservedVersion>=x.ExpectedVersion)&&evidence.Select(x=>x.ObservedVersion).Distinct().Count()==1);
     if(m.RoutingVersionId.HasValue){Require(m.RoutingVersionId!=Guid.Empty&&m.RoutingSourceVersion>0&&!string.IsNullOrWhiteSpace(m.RoutingSnapshotJson));Routing(m.RoutingSnapshotJson!,m.RoutingVersionId.Value,m.RoutingSourceVersion,m.PartId,m.TenantId,m.CompanyId);}
     else Require(string.IsNullOrWhiteSpace(m.RoutingSnapshotJson)&&m.RoutingSourceVersion==0);
     break;
    }
    case ManufacturingMethodObsoletedV1 m:Require(m.PartId!=Guid.Empty);break;
   }
  }
  catch(JsonException exception){throw new InvalidOperationException("Frozen released costing source is invalid.",exception);}
  catch(FormatException exception){throw new InvalidOperationException("Frozen released costing source pin is invalid.",exception);}
 }
 static BomSnapshotV1 Bom(string json,Guid id,long version,Guid part,Guid tenant,Guid company)
 {
  var root=Document(json,id,version,tenant,company);var bom=root.Deserialize<BomSnapshotV1>(JsonOptions);
  Require(bom!=null&&bom.Id==id&&bom.PartId==part&&bom.BomFamilyId!=Guid.Empty&&bom.BaseUomId!=Guid.Empty&&bom.BaseQuantity>0&&bom.YieldPercentage>0&&bom.YieldPercentage<=1&&(!bom.EffectiveTo.HasValue||bom.EffectiveTo>bom.EffectiveFrom)&&bom.Components is not null&&bom.Components.Count<=10000);
  return bom!;
 }
 static void Routing(string json,Guid id,long version,Guid part,Guid tenant,Guid company)
 {
  var root=Document(json,id,version,tenant,company);
  Require(root.TryGetProperty("SchemaVersion",out var schema)&&schema.TryGetInt32(out var schemaVersion)&&schemaVersion==1&&root.TryGetProperty("Routing",out _));
  var routing=root.GetProperty("Routing");Require(Identifier(routing,"Id")==id&&Integer(routing,"Version")==version);
  if(routing.TryGetProperty("Values",out var values)&&values.TryGetProperty("PartId",out _))Require(Identifier(values,"PartId")==part);
  Require(root.TryGetProperty("Operations",out var operations)&&operations.ValueKind==JsonValueKind.Array&&operations.GetArrayLength()<=10000);
 }
 static JsonElement Document(string json,Guid id,long version,Guid tenant,Guid company)
 {
  Require(id!=Guid.Empty&&version>0&&!string.IsNullOrWhiteSpace(json));
  using var document=JsonDocument.Parse(json);var root=document.RootElement;
  if(root.TryGetProperty("SnapshotJson",out var nested))
  {
   Require(Identifier(root,"Id")==id&&Integer(root,"Version")==version&&Identifier(root,"TenantId")==tenant&&Identifier(root,"CompanyId")==company&&nested.ValueKind==JsonValueKind.String&&!string.IsNullOrWhiteSpace(nested.GetString()));
   using var executable=JsonDocument.Parse(nested.GetString()!);return executable.RootElement.Clone();
  }
  return root.Clone();
 }
 static Guid Identifier(JsonElement root,string field)=>root.TryGetProperty(field,out var value)&&value.ValueKind==JsonValueKind.String&&value.TryGetGuid(out var id)?id:Guid.Empty;
 static long Integer(JsonElement root,string field)=>root.TryGetProperty(field,out var value)&&value.TryGetInt64(out var version)?version:0;
 static void Require(bool condition){if(!condition)throw new InvalidOperationException("Frozen released costing payload must match its immutable executable source, exact positive pins and explicit output-UOM evidence.");}
}
