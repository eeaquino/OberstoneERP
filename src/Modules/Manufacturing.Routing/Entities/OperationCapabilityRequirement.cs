using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing.Entities;
public class OperationCapabilityRequirement : SetupEntity
{
 public Guid RoutingOperationId {get;set;}
 public Guid CapabilityId {get;set;}
 public decimal MinimumProficiency {get;set;}=0.5m;
 public bool IsMandatory {get;set;}=true;
 public virtual RoutingOperation RoutingOperation {get;set;}=null!;
}
