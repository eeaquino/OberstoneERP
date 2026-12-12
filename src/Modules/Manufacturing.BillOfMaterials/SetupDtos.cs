using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;
public sealed class BomSearch
{
 public int Page {get;set;}=1; public int PageSize {get;set;}=25; public string? Search {get;set;}
 public Guid? PartId {get;set;} public Guid? PartRevisionId {get;set;} public Guid? SiteId {get;set;}
 public Guid[]? Ids {get;set;} public bool IncludeInactive {get;set;} public DateOnly? Date {get;set;}
 public bool Recursive {get;set;}=true;
 public decimal Quantity {get;set;}=1; public string Kind {get;set;}="Part";
}
public sealed class BomSave
{
 public string Code {get;set;}=""; public string Name {get;set;}=""; public string? Description {get;set;}
 public string VersionLabel {get;set;}="1"; public Guid PartId {get;set;} public Guid? PartRevisionId {get;set;}
 public Guid? SiteId {get;set;} public Guid BaseUomId {get;set;} public decimal BaseQuantity {get;set;}=1;
 public decimal YieldPercentage {get;set;}=1; public BOMType BomType {get;set;}
 public DateOnly EffectiveFrom {get;set;} public DateOnly? EffectiveTo {get;set;} public bool IsPrimary {get;set;}
}
public sealed class BomClone {public string VersionLabel {get;set;}=""; public string? Code {get;set;} public Guid? PartRevisionId {get;set;}}
public sealed class ComponentSave
{
 public Guid PartId {get;set;} public Guid? RevisionId {get;set;} public string RevisionPolicy {get;set;}="None";
 public int LineNumber {get;set;} public Guid UomId {get;set;} public decimal Quantity {get;set;}
 public decimal ScrapPercentage {get;set;} public decimal FixedScrapQuantity {get;set;}
 public BOMComponentType ComponentType {get;set;} public bool IsFixedQuantity {get;set;}
 public bool IsBackflush {get;set;} public Guid? SubAssemblyBomVersionId {get;set;}
 public string? Comment {get;set;} public string? ReferenceDesignator {get;set;}
}
public sealed class AlternateSave
{
 public Guid PartId {get;set;} public Guid? RevisionId {get;set;} public Guid UomId {get;set;} public int Priority {get;set;}
 public decimal ConversionFactor {get;set;}=1; public decimal MaxSubstitutionPercentage {get;set;}=1;
 public bool IsAutoSubstitute {get;set;} public DateOnly EffectiveFrom {get;set;} public DateOnly? EffectiveTo {get;set;}
}
public sealed record BomDto(Guid Id,Guid BomFamilyId,long Version,string Status,bool IsActive,string Name,string? Description,
 BomSnapshotV1 Definition, IReadOnlyList<BomReferenceDto> References,IReadOnlyList<string> AllowedActions);
public sealed record BomReferenceDto(Guid Id,string Kind,string Code,string Name,bool IsActive,ReferenceState State)
{ public bool IsSelectable {get;init;} public string? IneligibleReason {get;init;} }
public sealed record BomOptionDto(Guid Id,Guid BomFamilyId,string Code,string Name,string VersionLabel,Guid PartId,Guid? PartRevisionId,Guid? SiteId,bool IsSelectable,long Version);
public sealed record ExplosionLine(Guid ComponentId,Guid PartId,Guid? RevisionId,Guid UomId,decimal Quantity,int Level,string ComponentType,Guid BomVersionId);
public sealed record BomExplosion(Guid BomVersionId,decimal Quantity,DateOnly Date,IReadOnlyList<ExplosionLine> Lines,IReadOnlyList<BomSourceVersionV1> SourceVersions);
public sealed class BomReleaseOperation : SetupEntity
{
 public Guid BomVersionId {get;set;} public string Status {get;set;}="Pending"; public string IssuesJson {get;set;}="[]";
 public string Action {get;set;}="Release"; public string? Reason {get;set;}
}
public sealed record BomOperationDto(Guid Id,Guid BomVersionId,string Status,string IssuesJson,string StatusUrl);
