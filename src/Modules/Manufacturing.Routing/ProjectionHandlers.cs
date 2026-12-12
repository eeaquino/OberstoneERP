using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing;
internal static class RoutingProjectionHandlers
{
 internal static IServiceCollection Register(IServiceCollection services)
 {
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingPartHandler),typeof(PartChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingRevisionHandler),typeof(RevisionReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingInventoryHandler),typeof(InventoryReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingScopeHandler),typeof(ScopeReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingManufacturingHandler),typeof(ManufacturingReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingSupplierHandler),typeof(SupplierReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(RoutingSupplierServiceHandler),typeof(SupplierServiceReferenceChangedV1),"Manufacturing.Routing",RebuildHandlerRole.Projection));
  return services;
 }
}
