namespace OberstoneERP.Modules.Manufacturing.Routing.Contracts;
/// <summary>Immutable definition quote in released SnapshotJson.SubcontractQuotes. Nominal cost for output Q is Q * ServiceQuantityPerOutputUnits * UnitPrice. No dispatch, receipt, stock movement, currency conversion or inferred legacy hourly rate.</summary>
public sealed record RoutingSubcontractQuoteV1(
 Guid OperationId,Guid StableOperationId,Guid SupplierId,long SupplierVersion,string SupplierCode,
 Guid SupplierServiceId,long ServiceVersion,string ServiceCode,Guid CurrencyId,Guid ServiceUomId,
 decimal UnitPrice,decimal ServiceQuantityPerOutputUnits,string PricingBasis,
 DateOnly EffectiveFrom,DateOnly? EffectiveTo);
