using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

internal static class SealedCorrectionAssertions
{
 internal static async Task Run(VerificationDb db,Action<bool,string> check)
 {
  var tenant=Guid.NewGuid();var company=Guid.NewGuid();var generation=Guid.NewGuid();var context=new ExecutionContext();
  var bom=new Store<BillOfMaterialsModule>(db);var route=new Store<RoutingModule>(db);var engineering=new Store<EngineeringModule>(db);
  var services=new ServiceCollection().AddSingleton<IModuleStore<BillOfMaterialsModule>>(bom).AddSingleton<IModuleStore<RoutingModule>>(route).AddSingleton<IModuleStore<EngineeringModule>>(engineering).AddSingleton<IProjectionExecutionContext>(context).AddScoped<RoutingReferenceWriter>();
  using var provider=services.BuildServiceProvider();
  var registered=new ServiceCollection().AddBillOfMaterialsSetup().AddRoutingSetup().AddEngineeringSetup().Where(x=>x.ServiceType==typeof(ProjectionHandlerRegistration)).Select(x=>(ProjectionHandlerRegistration)x.ImplementationInstance!).ToArray();
  // Persist actual owner business rows in the SAME tenant/company to catch accidental invalidation/Advance.
  var actor=Guid.NewGuid();var family=new ManufacturingMethod{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,Code="SEALED-METHOD",Name="Unchanged method"};
  var definition=new MethodDefinition(Guid.NewGuid(),null,null,Guid.NewGuid(),null,4,0,4,0,new(2026,1,1),new(2027,1,1),0,100,true,"Phantom",[]);
  var released=new ManufacturingMethodVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,MethodId=family.Id,Version=11,VersionCode="RELEASED",Status="Released",ReleaseSnapshotJson="original immutable 12.5"};released.SetDefinition(definition);
  var waiting=new ManufacturingMethodVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,MethodId=family.Id,Version=12,VersionCode="WAITING",Status="Approved"};waiting.SetDefinition(definition);
  var operation=new EngineeringOperation{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,TargetId=waiting.Id,ExpectedVersion=12,Status="WaitingForReferences",Deadline=DateTimeOffset.UtcNow.AddHours(1)};waiting.ReleaseOperationId=operation.Id;db.AddRange(family,released,waiting,operation);await db.SaveChangesAsync();
  var businessBefore=Business(db);var seen=new HashSet<Type>();
  foreach(var entry in registered)
  {
   var canonical=Create(entry.EventType,tenant,company);var original=Change(canonical,version:4,corrupt:true);var id=GuidValue(canonical,"Id");var scopedCompany=GuidValue(canonical,"CompanyId");
   context.Current=new(entry.Owner,tenant,scopedCompany,generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1);
   var handler=ActivatorUtilities.CreateInstance(provider,entry.HandlerType);
   async Task Apply(IIntegrationEvent message)
   {
    var task=(Task)entry.HandlerType.GetMethod("HandleAsync")!.Invoke(handler,[message,CancellationToken.None])!;await task;
   }
   string Row()=>ReadRow(db,entry.Owner,tenant,scopedCompany,generation,id);
   await Apply(original);var before=Row();
   // Live equality and plain shadow equality cannot acquire correction authority from payload claims.
   context.Current=context.Current with{Kind=ProjectionExecutionKind.CurrentEvent};await Apply(canonical);check(Row()==before,entry.HandlerType.Name+" live equal ignored");
   context.Current=context.Current with{Kind=ProjectionExecutionKind.StandbyReplay};await Apply(canonical);check(Row()==before,entry.HandlerType.Name+" plain standby equal ignored");
   var valid=Scope(entry.Owner,tenant,scopedCompany,generation,canonical,seen.Count%2==0?ProjectionImportKind.AuthoritativeFrozen:ProjectionImportKind.DerivedReconciliation);
   foreach(var malformed in new[]{valid with{Import=valid.Import! with{CanonicalPayloadHash=new string('0',64)}},valid with{Import=valid.Import! with{SourceOwner="Unregistered.Owner"}},valid with{Import=valid.Import! with{FactEventId=Guid.NewGuid()}},valid with{Import=valid.Import! with{ContractName="Wrong.Contract"}}})
   {
    context.Current=malformed;await Apply(canonical);check(Row()==before,entry.HandlerType.Name+" mismatched sealed provenance cannot correct");
   }
   context.Current=valid with{Owner="Wrong.Consumer"};var scopeRejected=false;try{await Apply(canonical);}catch(Exception error)when(error is InvalidOperationException or System.Reflection.TargetInvocationException{InnerException:InvalidOperationException}){scopeRejected=true;}check(scopeRejected&&Row()==before,entry.HandlerType.Name+" wrong trusted consumer owner rejected before writes");
   context.Current=valid with{Kind=ProjectionExecutionKind.FrozenExport};var transactions=bom.Transactions+route.Transactions+engineering.Transactions;var readOnlyRejected=false;try{await Apply(canonical);}catch(Exception error)when(error is InvalidOperationException or System.Reflection.TargetInvocationException{InnerException:InvalidOperationException}){readOnlyRejected=true;}check(readOnlyRejected&&Row()==before&&bom.Transactions+route.Transactions+engineering.Transactions==transactions,entry.HandlerType.Name+" read-only handler rejects before transaction");
   var stale=Change(canonical,version:3);context.Current=Scope(entry.Owner,tenant,scopedCompany,generation,stale,ProjectionImportKind.AuthoritativeFrozen);await Apply(stale);check(Row()==before,entry.HandlerType.Name+" sealed lower source/facet version always ignored");
   // This context is a test-owned stand-in for infrastructure's ALREADY validated sealed claim.
   context.Current=valid;check(ProjectionSourceGuards.AllowEqualVersionCorrection(context,entry.Owner,canonical),entry.HandlerType.Name+" genuine bound contract/hash accepted");await Apply(canonical);
   check(CanonicalRow(db,entry.Owner,tenant,scopedCompany,generation,id,canonical),entry.HandlerType.Name+" sealed equal restores canonical owned row/facet");
   check(Business(db)==businessBefore&&bom.Events.Count+route.Events.Count+engineering.Events.Count==0,entry.HandlerType.Name+" correction does not mutate business/method/operations/ACK/outbox");seen.Add(entry.HandlerType);
  }
  check(seen.Count==23&&registered.All(x=>seen.Contains(x.HandlerType)),"Every registered upstream role handler covered by sealed correction matrix");
  // Historical executable release correction must not resurrect a newer eligibility tombstone.
  foreach(var routing in new[]{false,true})
  {
   var source=Create(routing?typeof(RoutingVersionReleasedV1):typeof(BomVersionReleasedV1),tenant,company);var sourceId=GuidValue(source,"Id");
   context.Current=new("Manufacturing.Engineering",tenant,company,generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1);
   if(routing)await new EngineeringRoutingReleasedHandler(engineering,context).HandleAsync((RoutingVersionReleasedV1)Change(source,corrupt:true));else await new EngineeringBomReleasedHandler(engineering,context).HandleAsync((BomVersionReleasedV1)Change(source,corrupt:true));
   IIntegrationEvent retirement=routing?new RoutingVersionChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=sourceId,Version=9,RoutingFamilyId=Guid.NewGuid(),Code="R",RoutingVersion="A",EffectiveFrom=new(2026,1,1),MinimumLotSize=0,MaximumLotSize=100,PartId=Guid.NewGuid(),RevisionId=Guid.NewGuid(),SiteId=Guid.NewGuid(),IsActive=false,IsReleased=true,Status="Archived"}:new BomVersionChangedV1{TenantId=tenant,CompanyId=company,Id=sourceId,Version=9,BomFamilyId=Guid.NewGuid(),PartId=Guid.NewGuid(),VersionLabel="A",IsActive=false,Status="Archived"};
   if(routing)await new EngineeringRoutingChangedHandler(engineering,context).HandleAsync((RoutingVersionChangedV1)retirement);else await new EngineeringBomChangedHandler(engineering,context).HandleAsync((BomVersionChangedV1)retirement);
   context.Current=Scope("Manufacturing.Engineering",tenant,company,generation,source,ProjectionImportKind.AuthoritativeFrozen);
   if(routing)await new EngineeringRoutingReleasedHandler(engineering,context).HandleAsync((RoutingVersionReleasedV1)source);else await new EngineeringBomReleasedHandler(engineering,context).HandleAsync((BomVersionReleasedV1)source);
   var row=db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==sourceId);
   check(row.SnapshotJson==JsonSerializer.Serialize(source,source.GetType())&&row.ReleaseSnapshotSourceVersion==4&&row.EligibilitySourceVersion==9&&row.SourceVersion==9&&!row.IsActive,"Sealed equal original "+(routing?"Routing":"BOM")+" restores 12.5 envelope/pins without reviving newer retirement");
   var staleRetirement=Change(retirement,version:8);context.Current=Scope("Manufacturing.Engineering",tenant,company,generation,staleRetirement,ProjectionImportKind.AuthoritativeFrozen);var frozen=JsonSerializer.Serialize(row);
   if(routing)await new EngineeringRoutingChangedHandler(engineering,context).HandleAsync((RoutingVersionChangedV1)staleRetirement);else await new EngineeringBomChangedHandler(engineering,context).HandleAsync((BomVersionChangedV1)staleRetirement);
   check(JsonSerializer.Serialize(row)==frozen,"Sealed lower "+(routing?"Routing":"BOM")+" eligibility facet cannot overwrite retirement");
  }
  // Preserve the established defensive ordinary same-clock tombstone exception; it is NOT generic correction authority.
  var ordinary=(PartChangedV1)Create(typeof(PartChangedV1),tenant,company);context.Current=new("Manufacturing.Engineering",tenant,company,generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1);var partHandler=new EngineeringPartHandler(engineering,context);await partHandler.HandleAsync(ordinary);
  var tombstone=ordinary with{EventId=Guid.NewGuid(),IsActive=false,Name="Original defensive tombstone"};await partHandler.HandleAsync(tombstone);var ordinaryRow=db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==ordinary.Id);check(!ordinaryRow.IsActive&&ordinaryRow.SourceVersion==4&&ordinaryRow.SnapshotJson==JsonSerializer.Serialize(tombstone),"Ordinary plain-shadow same-version inactive fact retains legacy defensive tombstone and original SnapshotJson");
  var attemptedRevival=ordinary with{EventId=Guid.NewGuid()};await partHandler.HandleAsync(attemptedRevival);check(!ordinaryRow.IsActive&&ordinaryRow.SnapshotJson==JsonSerializer.Serialize(tombstone),"Ordinary active-on-equal unsealed fact never revives defensive tombstone");
  context.Current=context.Current with{Kind=ProjectionExecutionKind.CurrentEvent};await partHandler.HandleAsync(attemptedRevival);check(!ordinaryRow.IsActive&&ordinaryRow.SnapshotJson==JsonSerializer.Serialize(tombstone),"Ordinary live active-on-equal also never revives tombstone");
  context.Current=Scope("Manufacturing.Engineering",tenant,company,generation,attemptedRevival,ProjectionImportKind.AuthoritativeFrozen);await partHandler.HandleAsync(attemptedRevival);check(ordinaryRow.IsActive&&ordinaryRow.SnapshotJson==JsonSerializer.Serialize(attemptedRevival),"Only sealed new-generation standby may restore authoritative active master at equal clock");
  var liveTenant=Guid.NewGuid();var liveOriginal=(PartChangedV1)Create(typeof(PartChangedV1),liveTenant,company);context.Current=new("Manufacturing.Engineering",liveTenant,company,generation,ProjectionExecutionKind.CurrentEvent,Guid.NewGuid(),1);await partHandler.HandleAsync(liveOriginal);var liveTombstone=liveOriginal with{EventId=Guid.NewGuid(),IsActive=false,Name="Live original defensive tombstone"};await partHandler.HandleAsync(liveTombstone);var liveRow=db.Set<EngineeringReference>().Single(x=>x.TenantId==liveTenant&&x.GenerationId==generation&&x.Id==liveOriginal.Id);check(!liveRow.IsActive&&liveRow.SnapshotJson==JsonSerializer.Serialize(liveTombstone),"Ordinary LIVE same-clock inactive exception preserves full original tombstone SnapshotJson");await partHandler.HandleAsync(liveOriginal with{EventId=Guid.NewGuid()});check(!liveRow.IsActive&&liveRow.SnapshotJson==JsonSerializer.Serialize(liveTombstone),"Ordinary LIVE inactive equality can never be reversed by unsealed equal active fact");
  check(Business(db)==businessBefore&&bom.Events.Count+route.Events.Count+engineering.Events.Count==0,"Entire23-role correction matrix has zero business/operations/publication effects");
 }
 static ProjectionExecutionScope Scope(string owner,Guid tenant,Guid company,Guid generation,IIntegrationEvent message,ProjectionImportKind kind)
 {
  var publisher=message.GetType().Assembly.GetName().Name!;var sourceOwner=publisher.EndsWith(".Contracts",StringComparison.Ordinal)?publisher[..^10]:publisher;
  var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message,message.GetType())));
  return new(owner,tenant,company,generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),3,false,new(Guid.NewGuid(),sourceOwner,7,message.EventId,message.GetType().FullName!,hash,kind));
 }
 static IIntegrationEvent Change(IIntegrationEvent source,long? version=null,bool corrupt=false)
 {
  var node=JsonSerializer.SerializeToNode(source,source.GetType())!.AsObject();node["EventId"]=Guid.NewGuid();if(version.HasValue)node["Version"]=version.Value;
  if(corrupt)
  {
   if(node.ContainsKey("IsActive"))node["IsActive"]=false; // Canonical active equality must not resurrect without sealed authority.
   if(node.ContainsKey("SnapshotJson"))node["SnapshotJson"]="{\"UnitPrice\":99}";
   else foreach(var key in new[]{"PartNumber","RevisionCode","Code","VersionLabel","RoutingVersion"})if(node.ContainsKey(key)){node[key]="SHADOW-WRONG";break;}
  }
  return (IIntegrationEvent)node.Deserialize(source.GetType())!;
 }
 static Guid GuidValue(IIntegrationEvent message,string property)=>(Guid)message.GetType().GetProperty(property)!.GetValue(message)!;
 static string Business(VerificationDb db)=>JsonSerializer.Serialize(new{Families=db.Set<ManufacturingMethod>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Methods=db.Set<ManufacturingMethodVersion>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Operations=db.Set<EngineeringOperation>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Selection=db.Set<EngineeringSelectionGuard>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Acks=db.Set<EngineeringReceipt>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Changes=db.Set<EngineeringChange>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),Executions=db.Set<EngineeringChangeExecution>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),BomOperations=db.Set<BomReleaseOperation>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),BomExecutions=db.Set<BomChangeExecutionReceipt>().AsNoTracking().OrderBy(x=>x.Id).ToArray(),RoutingExecutions=db.Set<RoutingChangeReceipt>().AsNoTracking().OrderBy(x=>x.Id).ToArray()});
 static string ReadRow(VerificationDb db,string owner,Guid tenant,Guid company,Guid generation,Guid id)=>owner switch
 {
  "Manufacturing.BillOfMaterials"=>JsonSerializer.Serialize(db.Set<BomReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id)),
  "Manufacturing.Routing"=>JsonSerializer.Serialize(db.Set<RoutingReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.SourceId==id)),
  _=>JsonSerializer.Serialize(db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id))
 };
 static bool CanonicalRow(VerificationDb db,string owner,Guid tenant,Guid company,Guid generation,Guid id,IIntegrationEvent message)
 {
  var json=JsonSerializer.Serialize(message,message.GetType());
  if(owner=="Manufacturing.Routing"){var row=db.Set<RoutingReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.SourceId==id);return row.Json==json&&row.IsActive;}
  if(owner=="Manufacturing.Engineering"){var row=db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id);return row.IsActive&&(message is BomVersionChangedV1 or RoutingVersionChangedV1?row.EligibilitySnapshotJson==json:row.SnapshotJson==json);}
  var expected=message switch{PartChangedV1 m=>m.PartNumber,RevisionReferenceChangedV1 m=>m.RevisionCode,InventoryReferenceChangedV1 m=>m.Code,ScopeReferenceChangedV1 m=>m.Code,_=>throw new Exception()};var bomRow=db.Set<BomReference>().Single(x=>x.TenantId==tenant&&x.CompanyId==company&&x.GenerationId==generation&&x.Id==id);return bomRow.Code==expected&&bomRow.IsActive;
 }
 internal static IIntegrationEvent Create(Type type,Guid tenant,Guid company)
 {
  var id=Guid.NewGuid();var part=Guid.NewGuid();var revision=Guid.NewGuid();var site=Guid.NewGuid();
  if(type==typeof(PartChangedV1))return new PartChangedV1{TenantId=tenant,CompanyId=company,Id=id,Version=4,PartNumber="CANONICAL",Name="Canonical",BaseUomId=Guid.NewGuid(),IsActive=true,ItemType="Manufactured",ProductType="Standard",SetupStatus="Draft",LifecycleStatus="Active",RevisionControl="None",SerialTracking="None",LotTracking="None"};
  if(type==typeof(RevisionReferenceChangedV1))return new RevisionReferenceChangedV1{TenantId=tenant,CompanyId=company,Id=id,Version=4,PartId=part,PartVersion=1,RevisionCode="CANONICAL",Status="Approved",IsActive=true};
  if(type==typeof(InventoryReferenceChangedV1))return new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=id,Version=4,Kind="Uom",Code="CANONICAL",Name="Canonical",IsActive=true};
  if(type==typeof(ScopeReferenceChangedV1))return new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,Kind="Site",Code="CANONICAL",Name="Canonical",IsActive=true};
  if(type==typeof(ManufacturingReferenceChangedV1))return new ManufacturingReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,Kind="WorkCenter",Code="CANONICAL",Name="Canonical",IsActive=true};
  if(type==typeof(BootstrapReferenceChangedV1))return new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=id,Version=4,Kind="Currency",Code="CANONICAL",Name="Canonical",IsActive=true};
  if(type==typeof(SupplierReferenceChangedV1))return new SupplierReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,Code="CANONICAL",Name="Canonical",Status="Approved",IsActive=true,IsDeleted=false};
  if(type==typeof(SupplierServiceReferenceChangedV1))return new SupplierServiceReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,Code="CANONICAL",Name="Canonical",Status="Approved",IsActive=true,IsDeleted=false,SupplierId=Guid.NewGuid(),ServiceType=SupplierServiceType.SubcontractOperation,CurrencyId=Guid.NewGuid(),ServiceUomId=Guid.NewGuid(),UnitPrice=12.5m,EffectiveFrom=new(2026,1,1),EffectiveTo=new(2027,1,1),PricingBasis="UnitService"};
  if(type==typeof(BomVersionReleasedV1))return new BomVersionReleasedV1{TenantId=tenant,CompanyId=company,Id=id,Version=4,BomFamilyId=Guid.NewGuid(),PartId=part,VersionLabel="CANONICAL",SnapshotJson="{\"UnitPrice\":12.5}",SourceVersions=[new("Part",part,4)]};
  if(type==typeof(BomVersionChangedV1))return new BomVersionChangedV1{TenantId=tenant,CompanyId=company,Id=id,Version=4,BomFamilyId=Guid.NewGuid(),PartId=part,VersionLabel="CANONICAL",Status="Active",IsActive=true};
  if(type==typeof(RoutingVersionReleasedV1))return new RoutingVersionReleasedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,RoutingFamilyId=Guid.NewGuid(),PartId=part,RevisionId=revision,SiteId=site,Code="CANONICAL",RoutingVersion="A",EffectiveFrom=new(2026,1,1),MinimumLotSize=0,MaximumLotSize=100,SnapshotJson="{\"UnitPrice\":12.5}",SourceEvidence=[new("Inventory.Items","Part",part,4,Guid.NewGuid(),DateTimeOffset.UtcNow)]};
  if(type==typeof(RoutingVersionChangedV1))return new RoutingVersionChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=id,Version=4,RoutingFamilyId=Guid.NewGuid(),PartId=part,RevisionId=revision,SiteId=site,Code="CANONICAL",RoutingVersion="A",EffectiveFrom=new(2026,1,1),MinimumLotSize=0,MaximumLotSize=100,Status="Active",IsActive=true,IsReleased=true};
  throw new Exception("Uncovered registered event "+type.Name);
 }
}
