using System.Text.Json.Serialization;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
namespace OberstoneERP.Modules.Purchasing.Common.Setup;
public sealed class SupplierQuery
{
 public Guid Id {get;set;}
 public Guid[] Ids {get;set;}=[];
 public string? Search {get;set;}
 public int Page {get;set;}=1;
 public int PageSize {get;set;}=25;
 public bool IncludeInactive {get;set;}
 public Guid? SupplierId {get;set;}
 public SupplierServiceType? ServiceType {get;set;}
 public DateOnly? EffectiveOn {get;set;}
}
public class SupplierWrite
{
 public Guid Id {get;set;}
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public bool IsActive {get;set;}=true;
 public Guid SupplierId {get;set;}
 public SupplierServiceType ServiceType {get;set;}
 public Guid CurrencyId {get;set;}
 public Guid ServiceUomId {get;set;}
 // Required even when zero; omission must never silently create a free offering.
 public virtual decimal UnitPrice {get;set;}
 public DateOnly EffectiveFrom {get;set;}
 public DateOnly? EffectiveTo {get;set;}
}
public sealed class SupplierServiceWrite:SupplierWrite
{
 [JsonRequired] public override decimal UnitPrice {get;set;}
}
public sealed class SupplierDto
{
 public Guid Id {get;set;}
 public Guid TenantId {get;set;}
 public Guid CompanyId {get;set;}
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public bool IsActive {get;set;}
 public bool IsDeleted {get;set;}
 public bool IsEligible {get;set;}
 public string Status {get;set;}="";
 public long Version {get;set;}
 public Guid? SupplierId {get;set;}
 public SupplierServiceType? ServiceType {get;set;}
 public Guid? CurrencyId {get;set;}
 public Guid? ServiceUomId {get;set;}
 public decimal? UnitPrice {get;set;}
 public DateOnly? EffectiveFrom {get;set;}
 public DateOnly? EffectiveTo {get;set;}
 public string PricingBasis {get;set;}="UnitService";
 public DateTimeOffset CreatedAt {get;set;}
 public DateTimeOffset ModifiedAt {get;set;}
 public Guid CreatedBy {get;set;}
 public Guid ModifiedBy {get;set;}
 public long? CompanySourceVersion {get;set;}
 public DateTimeOffset? CompanyObservedAt {get;set;}
 public long? SupplierSourceVersion {get;set;}
 public long? CurrencySourceVersion {get;set;}
 public DateTimeOffset? CurrencyObservedAt {get;set;}
 public long? UomSourceVersion {get;set;}
 public DateTimeOffset? UomObservedAt {get;set;}
}
