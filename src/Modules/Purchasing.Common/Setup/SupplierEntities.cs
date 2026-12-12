using OberstoneERP.Setup;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
public sealed class SupplySupplier:SetupEntity
{
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public string Status {get;set;}="Draft";
 public bool IsDeleted {get;set;}
}
public sealed class SupplierService:SetupEntity
{
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public string Status {get;set;}="Draft";
 public bool IsDeleted {get;set;}
 public Guid SupplierId {get;set;}
 public SupplierServiceType ServiceType {get;set;}
 public Guid CurrencyId {get;set;}
 public Guid ServiceUomId {get;set;}
 public decimal UnitPrice {get;set;}
 public DateOnly EffectiveFrom {get;set;}
 public DateOnly? EffectiveTo {get;set;}
}
public sealed class PurchasingCatalogReference:ProjectionEntity
{
 public string Kind {get;set;}="";
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public bool IsDeleted {get;set;}
 public DateTimeOffset ObservedAt {get;set;}
}
public sealed class PurchasingBootstrapReceipt:SetupEntity
{
 public string Resource {get;set;}="";
 public int PublishedCount {get;set;}
 public Guid CorrelationId {get;set;}
}
