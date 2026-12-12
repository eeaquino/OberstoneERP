using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Entities;
static class AdjustmentTypeAcceptance
{
 public static async Task Run(TestDb db,Store store,Scope scope,Action<bool,string> check)
 {
  var service=new AdjustmentTypeService(store,scope);
  DefaultHttpContext Context(long? version=null){var context=new DefaultHttpContext();if(version.HasValue)context.Request.Headers.IfMatch=$"\"{version}\"";return context;}
  async Task Reject(Func<Task> action,int status,string label){try{await action();throw new Exception("Expected rejection: "+label);}catch(ApiException e){check(e.Status==status,label);}}
  var body=new AdjustmentTypeSave(" scrap "," Scrap write-off "," reason ",RequiresReason:true);
  var row=await service.Save(null,body,Context(),default);check(row.Values.Code=="SCRAP"&&row.Values.Name=="Scrap write-off"&&row.Audit.CreatedBy==scope.UserId,"adjustment type normalizes unique code/name and authenticated audit");
  var created=store.Events.OfType<CostAdjustmentTypeChangedV1>().Last();check(created.Id==row.Id&&created.Version==1&&created.Direction=="Decrease"&&created.IsActive&&!created.IsDeleted&&created.RequiresReason,"typed adjustment catalog snapshot carries owner identity/source direction flags");
  await Reject(()=>service.Save(null,body,Context(),default),409,"adjustment code reserved company-wide");
  await Reject(()=>service.Save(row.Id,body,Context(),default),428,"adjustment edit requires ETag");await Reject(()=>service.Save(row.Id,body,Context(99),default),412,"adjustment stale ETag rejected");
  var legacyAccount=Guid.NewGuid();db.Set<CostAdjustmentType>().Single(x=>x.Id==row.Id).DefaultOffsetAccountId=legacyAccount;await db.SaveChangesAsync();
  row=await service.Save(row.Id,body with{Name="Damage",Direction="Increase",RequiresApproval=false,RequiresReason=false,AllowCycleCount=false,SortOrder=2},Context(row.Version),default);
  check(row.Version==2&&row.Values.Direction=="Increase"&&row.Audit.ModifiedBy==scope.UserId,"adjustment classifications and non-economic policy flags update with versioned audit");
  check(db.Set<CostAdjustmentType>().Single(x=>x.Id==row.Id).DefaultOffsetAccountId==legacyAccount&&!JsonSerializer.Serialize(row).Contains("OffsetAccount",StringComparison.OrdinalIgnoreCase),"catalog neither writes nor exposes legacy GL authority");
  bool Unknown(string json){try{JsonSerializer.Deserialize<AdjustmentTypeWriteRequest>(json);return false;}catch(JsonException){return true;}}
  check(Unknown("{\"Values\":{\"Code\":\"T\",\"Name\":\"T\",\"DefaultOffsetAccountId\":\""+Guid.NewGuid()+"\"}}"),"unknown writable GL account field rejected by strict DTO");
  check(Unknown("{\"TenantId\":\""+scope.TenantId+"\",\"Values\":{\"Code\":\"T\",\"Name\":\"T\"}}"),"unknown tenant/audit request field rejected rather than bound");
  await Reject(()=>service.Save(null,body with{Code="X",Direction="0"},Context(),default),422,"numeric direction not accepted as symbolic enum");
  await Reject(()=>service.Save(null,body with{Code="X",SortOrder=-1},Context(),default),422,"negative catalog sort order rejected");
  var adjustment=new CostAdjustment{Id=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,CostAdjustmentTypeId=row.Id,ItemId=Guid.NewGuid(),AdjustmentNumber="TEST-REFERENCE",AdjustmentDate=DateTime.UtcNow,CreatedAt=DateTime.UtcNow,CreatedBy=scope.UserId};db.Add(adjustment);await db.SaveChangesAsync();
  await Reject(()=>service.Save(row.Id,body with{Direction="Decrease"},Context(row.Version),default),409,"referenced adjustment direction cannot rewrite historical type semantics");
  await Reject(()=>service.Archive(row.Id," ",Context(row.Version),default),422,"catalog archive requires audit reason");row=await service.Archive(row.Id," replaced ",Context(row.Version),default);
  var archived=store.Events.OfType<CostAdjustmentTypeChangedV1>().Last();check(row.IsArchived&&!row.Values.IsActive&&row.Audit.ArchivedBy==scope.UserId&&row.Audit.ArchiveReason=="replaced"&&archived.IsDeleted&&!archived.IsActive,"archive publishes retained versioned tombstone and authenticated reason");
  check(db.Set<CostAdjustment>().Single(x=>x.Id==adjustment.Id).CostAdjustmentTypeId==row.Id&&!db.Set<CostAdjustment>().Single(x=>x.Id==adjustment.Id).IsPosted,"catalog archive preserves adjustment history without stock or journal effects");
  await Reject(()=>service.Save(row.Id,body with{IsActive=true},Context(row.Version),default),409,"archived type cannot reactivate through generic edit");await Reject(()=>service.Save(null,body,Context(),default),409,"archived adjustment code cannot be reused");
  check(service.List(new()).Items.Count==0&&service.List(new(){Ids=row.Id.ToString()}).Items.Single().IsArchived,"archived type hidden in active list but available for saved-ID hydration");
  check(!service.Options(new(){Ids=row.Id.ToString()}).Items.Single().IsSelectable,"archived hydrated adjustment option unavailable for new selection");
  var other=new AdjustmentTypeService(store,new Scope{TenantId=Guid.NewGuid(),CompanyId=scope.CompanyId});await Reject(()=>Task.FromResult(other.Get(row.Id,Context())),404,"cross-tenant catalog existence hidden");
  scope.Allowed=false;await Reject(()=>Task.FromResult(service.Get(row.Id,Context())),403,"catalog read permission enforced");scope.Allowed=true;
  var live=await service.Save(null,body with{Code="Z_ALT",Name="Active",Direction="Decrease"},Context(),default);
  var beforeVersion=service.Get(row.Id,Context()).Version;var first=await service.PublishSnapshots(new(){PageSize=1},default);var second=await service.PublishSnapshots(new(){PageSize=1,AfterCode=first.NextCode,AfterId=first.NextId},default);
  check(first.Items.Single().Id==row.Id&&first.Items.Single().IsDeleted&&first.HasMore&&second.Items.Single().Id==live.Id&&!second.HasMore,"bounded snapshot bootstrap keyset includes archived and active owner sources");
  var again=await service.PublishSnapshots(new(){PageSize=100},default);check(again.Items.Single(x=>x.Id==row.Id).SourceVersion==beforeVersion&&again.Items.Single(x=>x.Id==row.Id).EventId!=first.Items.Single().EventId&&service.Get(row.Id,Context()).Version==beforeVersion,"bootstrap publishes fresh EventIds while preserving source versions and catalog audit");
  await Reject(()=>service.PublishSnapshots(new(){AfterCode="SCRAP"},default),422,"partial snapshot cursor rejected");
  await Reject(()=>service.PublishSnapshots(new(){AfterCode="SCRAP",AfterId=Guid.Empty},default),422,"empty snapshot cursor identity rejected");
  check(service.List(new(){PageSize=4000}).PageSize==100,"large requested type dropdown remains bounded");
  var eventCount=store.Events.Count;store.FailPublish=true;try{await service.Save(null,body with{Code="ROLLBACK"},Context(),default);throw new Exception("Expected type outbox failure");}catch(InvalidOperationException){}store.FailPublish=false;
  check(!db.Set<CostAdjustmentType>().Any(x=>x.Code=="ROLLBACK")&&store.Events.Count==eventCount,"type catalog write and source outbox rollback together");
  check(service.Validate(body with{Code="CHECK",Name="Valid"}).IsReady,"unsaved adjustment type validation uses owner company/catalog only");
 }
}
