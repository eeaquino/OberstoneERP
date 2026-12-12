using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using System.Text.Json;

public static class RoutingChecks
{
 public static async Task Run(SourceDb db,Guid tenant,Guid company,Guid company2,Guid foreign,Action<bool,string> check,Func<Func<Task>,Task> unknown)
 {
  var now=DateTimeOffset.UtcNow;var id=Guid.NewGuid();var part=Guid.NewGuid();var rev=Guid.NewGuid();var site=Guid.NewGuid();var family=Guid.NewGuid();var service=Guid.NewGuid();
  var values=new HeaderInput{Code="RT",Name="Routing",PartId=part,RevisionId=rev,SiteId=site,RoutingVersion="A",EffectiveFrom=new(2026,1,1),MaximumLotSize=100};
  var op=new OperationDto(Guid.NewGuid(),Guid.NewGuid(),2,new(){Code="CUT",Name="Cut",WorkCenterId=Guid.NewGuid(),IsSubcontract=true,SupplierServiceId=service,RequiredSupplierVersion=7,RequiredServiceVersion=9,ServiceQuantityPerOutputUnits=2},[]);
  var dto=new RoutingDto(id,family,5,"Active",values,[op]);
  var quote=new RoutingSubcontractQuoteV1(op.Id,op.StableOperationId,Guid.NewGuid(),7,"SUP",service,9,"SVC",Guid.NewGuid(),Guid.NewGuid(),12.5m,2,"UnitService",values.EffectiveFrom,null);
  var evidence=new[]{new RoutingSourceEvidenceV1("Purchasing.Common","SupplierService",service,9,Guid.NewGuid(),now)};
  var snapshot=JsonSerializer.Serialize(new{SchemaVersion=1,Routing=dto,Operations=dto.Operations,SubcontractQuotes=new[]{quote},SourceEvidence=evidence,OwnerSnapshots=new[]{new{Owner="Purchasing.Common",Kind="SupplierService",SourceId=service,SourceVersion=9,Snapshot=new{Id=service,Version=9,UnitPrice=12.5m,CurrencyId=quote.CurrencyId,ServiceUomId=quote.ServiceUomId}}}});
  var row=new RoutingHeader{Id=id,TenantId=tenant,CompanyId=company,RoutingFamilyId=family,Code="RT",Name="Routing",RoutingVersion="A",ItemId=part,RevisionId=rev,SiteId=site,Version=8,Status=RoutingStatus.Archived,IsActive=false,ApprovedAt=now.UtcDateTime,EffectiveFrom=values.EffectiveFrom,MaximumLotSize=100,ReleasedSnapshotJson=snapshot,CreatedAt=now};
  db.Add(row);db.Add(new RoutingHeader{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company2,RoutingFamilyId=Guid.NewGuid(),Code="RT2",Name="Draft",RoutingVersion="A",ItemId=part,RevisionId=rev,SiteId=site,Version=1,Status=RoutingStatus.Draft,EffectiveFrom=values.EffectiveFrom,MaximumLotSize=100,CreatedAt=now});
  db.Add(new RoutingHeader{Id=Guid.NewGuid(),TenantId=foreign,CompanyId=company,RoutingFamilyId=Guid.NewGuid(),Code="FOREIGN",Name="Hidden",RoutingVersion="A",ItemId=part,RevisionId=rev,SiteId=site,Version=1,EffectiveFrom=values.EffectiveFrom,MaximumLotSize=100,CreatedAt=now});
  await db.SaveChangesAsync();var store=new ReadStore<RoutingModule>(db);var exporter=new RoutingFrozenReferenceExporter(store);FrozenExportRequest Request(int size=1)=>new(Guid.NewGuid(),Guid.NewGuid(),tenant,exporter.Owner,Guid.NewGuid(),1,size);
  var sink=new Sink();await exporter.ExportAsync(Request(),sink,default);
  check(sink.Facts.Count==3,"Routing facets include both companies, omit other tenant");
  var changed=(RoutingVersionChangedV1)sink.Facts.Single(x=>x.Key==$"routing/{id:D}/eligibility").Fact;var released=(RoutingVersionReleasedV1)sink.Facts.Single(x=>x.Key==$"routing/{id:D}/release").Fact;
  check(changed.Version==8&&!changed.IsActive&&changed.Status=="Archived"&&changed.IsReleased,"Routing current tombstone independent from history");
  check(released.Version==5&&released.SnapshotJson==snapshot&&released.SourceEvidence.SequenceEqual(evidence),"Legacy routing snapshot has actual historical version and frozen evidence");
  using(var document=JsonDocument.Parse(released.SnapshotJson)){var frozen=document.RootElement.GetProperty("SubcontractQuotes")[0].Deserialize<RoutingSubcontractQuoteV1>()!;check(frozen.UnitPrice==12.5m&&frozen.CurrencyId==quote.CurrencyId&&frozen.ServiceUomId==quote.ServiceUomId&&frozen.SupplierVersion==7&&frozen.ServiceVersion==9,"Exact approved 12.5 quote/currency/UOM/supplier/service pins preserved");}
  row.Operations.Add(new RoutingOperation{Id=Guid.NewGuid(),RoutingHeaderId=id,WorkCenterId=Guid.NewGuid(),Code="MUTABLE",Name="Never export",RunTimePerUnitHours=999});
  sink=new();await exporter.ExportAsync(Request(100),sink,default);check(((RoutingVersionReleasedV1)sink.Facts.Single(x=>x.Key.EndsWith("/release")).Fact).SnapshotJson==snapshot,"No reconstruction from current mutable operations");row.Operations.Clear();
  row.ReleasedEventJson=JsonSerializer.Serialize(released with{EventId=Guid.NewGuid()});await db.SaveChangesAsync();sink=new();await exporter.ExportAsync(Request(),sink,default);check(((RoutingVersionReleasedV1)sink.Facts.Single(x=>x.Key.EndsWith("/release")).Fact).Version==5,"New persisted concrete release envelope exported");
  row.ReleasedSnapshotJson="{}";await db.SaveChangesAsync();await unknown(()=>exporter.ExportAsync(Request(),new Sink(),default));row.ReleasedSnapshotJson=snapshot;row.ReleasedEventJson=null;
  var badSnapshot=JsonSerializer.Serialize(new{SchemaVersion=1,Routing=dto with{Version=0},Operations=dto.Operations,SubcontractQuotes=new[]{quote},SourceEvidence=evidence});row.ReleasedSnapshotJson=badSnapshot;await db.SaveChangesAsync();await unknown(()=>exporter.ExportAsync(Request(),new Sink(),default));
  row.ReleasedSnapshotJson=snapshot;await db.SaveChangesAsync();check(row.Version==8&&store.Mutations==0,"Routing source export never changes version/outbox/publisher");
  using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{await exporter.ExportAsync(Request(),new Sink(),canceled.Token);throw new Exception("Expected cancellation");}catch(OperationCanceledException){check(true,"Routing cancel honored");}}
  await unknown(()=>exporter.ExportAsync(Request(101),new Sink(),default));
 }
}
