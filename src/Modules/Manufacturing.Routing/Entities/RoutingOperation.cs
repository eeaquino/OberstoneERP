using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing.Entities;
public class RoutingOperation : SetupEntity
{
 public Guid RoutingHeaderId {get;set;}
 public Guid StableOperationId {get;set;}
 public int OperationSequence {get;set;}
 public Guid? OperationMasterId {get;set;}
 public Guid WorkCenterId {get;set;}
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public string? Description {get;set;}
 public decimal SetupTimeHours {get;set;}
 public decimal RunTimePerUnitHours {get;set;}
 public decimal FixedRunTimeHours {get;set;}
 public decimal QueueTimeHours {get;set;}
 public decimal WaitTimeHours {get;set;}
 public decimal MoveTimeHours {get;set;}
 public bool NoGapFromPrevious {get;set;}
 public decimal? MaxDelayFromPreviousHours {get;set;}
 public Guid? DefaultResourceId {get;set;}
 public Guid? AlternateResourceGroupId {get;set;}
 public Guid? CapabilityId {get;set;}
 public int MinimumCrewSize {get;set;}=1;
 public bool AllowOverlap {get;set;}
 public decimal MinimumTransferQuantity {get;set;}=1;
 public bool IsSubcontract {get;set;}
 public Guid? SupplierServiceId {get;set;}
 public long? RequiredSupplierVersion {get;set;}
 public long? RequiredServiceVersion {get;set;}
 public decimal ServiceQuantityPerOutputUnits {get;set;}
 public decimal ScrapPercentage {get;set;}
 public string? WorkInstructions {get;set;}
 public virtual RoutingHeader RoutingHeader {get;set;}=null!;
 public virtual ICollection<OperationCapabilityRequirement> CapabilityRequirements {get;set;}=[];
}
