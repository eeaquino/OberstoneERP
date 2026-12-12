namespace OberstoneERP.Modules.Quality.Inspections.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Common.Entities;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class QualityInspectionPlanAssignment : BaseEntity
{
    public Guid QualityInspectionPlanId { get; set; }
    public Guid? OperationMasterId { get; set; }
    public Guid? RoutingOperationId { get; set; }
    public Guid? WorkOrderOperationId { get; set; }
    public InspectionAssignmentType AssignmentType { get; set; } = InspectionAssignmentType.Production;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual QualityInspectionPlan QualityInspectionPlan { get; set; } = null!;
    public virtual OperationMaster? OperationMaster { get; set; }
    public virtual RoutingOperation? RoutingOperation { get; set; }
    public virtual WorkOrderOperation? WorkOrderOperation { get; set; }
}

public enum InspectionAssignmentType
{
    Setup = 0,
    Production = 1
}
