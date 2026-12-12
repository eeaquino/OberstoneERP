using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class AdjustmentTypeReferenceHandler(ReferenceWriter writer):IIntegrationEventHandler<CostAdjustmentTypeChangedV1>
{
 public Task HandleAsync(CostAdjustmentTypeChangedV1 m,CancellationToken ct=default)=>writer.ApplyAsync<AdjustmentTypeProjection>(m.EventId,m.TenantId,m.CompanyId,m.Id,m.Version,nameof(AdjustmentTypeReferenceHandler),x=>{x.Code=m.Code;x.Name=m.Name;x.Direction=m.Direction;x.AllowsPositive=m.Direction=="Increase";x.AllowsNegative=m.Direction=="Decrease";x.RequiresApproval=m.RequiresApproval;x.RequiresReason=m.RequiresReason;x.AllowManualAdjustment=m.AllowManualAdjustment;x.AllowPhysicalInventory=m.AllowPhysicalInventory;x.AllowCycleCount=m.AllowCycleCount;x.IsActive=m.IsActive && !m.IsDeleted;x.ObservedAt=DateTimeOffset.UtcNow;},ct,m);
}
