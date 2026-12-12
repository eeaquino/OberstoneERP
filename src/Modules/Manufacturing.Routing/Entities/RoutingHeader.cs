using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Routing.Entities;
public class RoutingHeader : SetupEntity
{
 public Guid RoutingFamilyId {get;set;}
 public Guid? SiteId {get;set;}
 public Guid ItemId {get;set;}
 public Guid RevisionId {get;set;}
 public string Code {get;set;}="";
 public string Name {get;set;}="";
 public string? Description {get;set;}
 public string RoutingVersion {get;set;}="1.0";
 public bool IsPrimary {get;set;}
 public RoutingStatus Status {get;set;}=RoutingStatus.Draft;
 public decimal MinimumLotSize {get;set;}
 public decimal MaximumLotSize {get;set;}=999999999999m;
 public DateOnly EffectiveFrom {get;set;}
 public DateOnly? EffectiveTo {get;set;}
 public Guid? ApprovedBy {get;set;}
 public DateTime? ApprovedAt {get;set;}
 public string? ReleasedSnapshotJson {get;set;}
 public string? ReleasedEventJson {get;set;}
 public virtual ICollection<RoutingOperation> Operations {get;set;}=[];
}
public enum RoutingStatus { Draft=0, Active=1, Inactive=2, Archived=3 }
