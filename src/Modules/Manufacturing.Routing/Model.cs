using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing;
public sealed class RoutingModule;
public sealed class RoutingReference:ProjectionEntity
{
 public string Owner {get;set;}="";public string Kind {get;set;}="";public string Code {get;set;}="";public string Name {get;set;}="";public string Json {get;set;}="";public Guid SourceId {get;set;} public long SourceVersion {get;set;} public Guid EventId {get;set;}public DateTimeOffset SourceTimestamp {get;set;}public DateTimeOffset ObservedAt {get;set;}
}
public sealed class RoutingChangeReceipt:SetupEntity
{
 public Guid ChangeId {get;set;}public long ApprovedChangeVersion {get;set;}public Guid LineId {get;set;}public string ApprovedPayloadDigest {get;set;}="";public string CommandDigest {get;set;}="";public string ResultJson {get;set;}="";public string ApprovedRequestJson {get;set;}="";public string AuthorityDigest {get;set;}="";
}
public class HeaderInput
{
 public string Code {get;set;}="";public string Name {get;set;}="";public string? Description {get;set;}public Guid PartId {get;set;}public Guid RevisionId {get;set;}public Guid SiteId {get;set;}public string RoutingVersion {get;set;}="1.0";public bool IsPrimary {get;set;}public decimal MinimumLotSize {get;set;}public decimal MaximumLotSize {get;set;}=999999999999m;public DateOnly EffectiveFrom {get;set;}public DateOnly? EffectiveTo {get;set;}
}
public class OperationInput
{
 public int OperationSequence {get;set;}public Guid? OperationMasterId {get;set;}public Guid WorkCenterId {get;set;}public string Code {get;set;}="";public string Name {get;set;}="";public string? Description {get;set;}public decimal SetupTimeHours {get;set;}public decimal RunTimePerUnitHours {get;set;}public decimal FixedRunTimeHours {get;set;}public decimal QueueTimeHours {get;set;}public decimal WaitTimeHours {get;set;}public decimal MoveTimeHours {get;set;}public bool NoGapFromPrevious {get;set;}public decimal? MaxDelayFromPreviousHours {get;set;}public Guid? DefaultResourceId {get;set;}public Guid? AlternateResourceGroupId {get;set;}public Guid? CapabilityId {get;set;}public int MinimumCrewSize {get;set;}=1;public bool AllowOverlap {get;set;}public decimal MinimumTransferQuantity {get;set;}=1;public bool IsSubcontract {get;set;}public Guid? SupplierServiceId {get;set;}public long? RequiredSupplierVersion {get;set;}public long? RequiredServiceVersion {get;set;}public decimal ServiceQuantityPerOutputUnits {get;set;}public decimal ScrapPercentage {get;set;}public string? WorkInstructions {get;set;}
}
public class RequirementInput {public Guid CapabilityId {get;set;}public decimal MinimumProficiency {get;set;}=0.5m;public bool IsMandatory {get;set;}=true;}
public sealed record RequirementDto(Guid Id,long Version,Guid CapabilityId,decimal MinimumProficiency,bool IsMandatory);
public sealed record OperationDto(Guid Id,Guid StableOperationId,long Version,OperationInput Values,IReadOnlyList<RequirementDto> Requirements);
public sealed record RoutingDto(Guid Id,Guid RoutingFamilyId,long Version,string Status,HeaderInput Values,IReadOnlyList<OperationDto> Operations);
