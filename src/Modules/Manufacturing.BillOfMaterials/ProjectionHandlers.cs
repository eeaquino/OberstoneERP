using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;
internal static class BomProjectionHandlers
{
 internal static IServiceCollection Register(IServiceCollection services)
 {
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(BomPartReferenceHandler),typeof(PartChangedV1),"Manufacturing.BillOfMaterials",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(BomRevisionReferenceHandler),typeof(RevisionReferenceChangedV1),"Manufacturing.BillOfMaterials",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(BomInventoryReferenceHandler),typeof(InventoryReferenceChangedV1),"Manufacturing.BillOfMaterials",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(BomScopeReferenceHandler),typeof(ScopeReferenceChangedV1),"Manufacturing.BillOfMaterials",RebuildHandlerRole.Projection));
  return services;
 }
}
