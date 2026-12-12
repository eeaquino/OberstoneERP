using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

internal static class EngineeringCanonicalAssertions
{
 internal static async Task Run(VerificationDb db,Action<bool,string> check)
 {
  var tenant=Guid.NewGuid();var company=Guid.NewGuid();var company2=Guid.NewGuid();var generation=Guid.NewGuid();var context=new ExecutionContext();var store=new Store<EngineeringModule>(db);
  var bindings=new ProjectionDatasetBinding(Guid.NewGuid(),Guid.NewGuid(),tenant,generation,new string('A',64),220,"Manufacturing.Engineering",new string('B',64),7);
  var dataset=new ProjectionFactDataset(bindings,EngineeringExpectedProjectionBuilder.Sources,100);
  var reader=new Facts(dataset);var expectedBuilder=new EngineeringExpectedProjectionBuilder(reader);var strict=new ReadStore(db);var actualReader=new EngineeringActualProjectionReader(strict,context);
  var registrations=new ServiceCollection().AddEngineeringSetup();var roles=registrations.Where(x=>x.ServiceType==typeof(ProjectionHandlerRegistration)).Select(x=>(ProjectionHandlerRegistration)x.ImplementationInstance!).ToArray();
  check(roles.Length==12&&EngineeringExpectedProjectionBuilder.Sources.Count==12,"Engineering canonical source recipes cover its twelve closed upstream roles");
  check(typeof(EngineeringExpectedProjectionBuilder).GetConstructors().Single().GetParameters().Select(x=>x.ParameterType).SequenceEqual([typeof(IFrozenProjectionFactReader)]),"Expected builder cannot receive a store, handler, receipt or old projection");
  var baseline=roles.Select(x=>SealedCorrectionAssertions.Create(x.EventType,tenant,company)).ToArray();
  var bom=baseline.OfType<BomVersionReleasedV1>().Single();var routing=baseline.OfType<RoutingVersionReleasedV1>().Single();
  for(var i=0;i<baseline.Length;i++)
  {
   if(baseline[i] is BomVersionChangedV1 status)baseline[i]=status with{Id=bom.Id,BomFamilyId=bom.BomFamilyId,PartId=bom.PartId,Version=9,Status="Archived",IsActive=false};
   if(baseline[i] is RoutingVersionChangedV1 routeStatus)baseline[i]=routeStatus with{Id=routing.Id,RoutingFamilyId=routing.RoutingFamilyId,PartId=routing.PartId,RevisionId=routing.RevisionId,SiteId=routing.SiteId};
   reader.Add(baseline[i],ProjectionFactOrigin.AuthoritativeFrozen,i);
  }
  for(var i=0;i<240;i++)
  {
   var id=Guid.Parse($"00000000-0000-0000-0000-{i/2+1:D12}");var prototype=(PartChangedV1)SealedCorrectionAssertions.Create(typeof(PartChangedV1),tenant,i%2==0?company:company2);
   reader.Add(prototype with{Id=id,PartNumber="P"+i,Name="Source part "+i,IsActive=i%3!=0},ProjectionFactOrigin.AuthoritativeFrozen,12+i);
  }
  var part=baseline.OfType<PartChangedV1>().Single();
  var derived=part with{EventId=Guid.NewGuid(),Name="Sealed derived canonical",Timestamp=part.Timestamp.AddMinutes(1)};reader.Add(derived,ProjectionFactOrigin.DerivedFrozen,0);
  var delta=derived with{EventId=Guid.NewGuid(),Version=5,Name="Bounded higher delta",Timestamp=derived.Timestamp.AddMinutes(1)};reader.Add(delta,ProjectionFactOrigin.PostFreezeDelta,101);
  reader.Add(part with{EventId=Guid.NewGuid(),Version=3},ProjectionFactOrigin.PostFreezeDelta,102);
  // Ordinary defensive tombstone and attempted unsealed revival remain explicit expected-source rules.
  var tombstone=delta with{EventId=Guid.NewGuid(),IsActive=false,Name="Defensive original equal-clock tombstone"};reader.Add(tombstone,ProjectionFactOrigin.PostFreezeDelta,103);
  reader.Add(delta with{EventId=Guid.NewGuid(),Name="Must never revive equal clock"},ProjectionFactOrigin.PostFreezeDelta,104);
  var actor=Guid.NewGuid();var family=new ManufacturingMethod{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,Code="CANONICAL-BUSINESS",Name="Untouched"};
  var method=new ManufacturingMethodVersion{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CreatedBy=actor,ModifiedBy=actor,MethodId=family.Id,Version=17,VersionCode="A",Status="Released",ReleaseSnapshotJson="old cached current readiness is NOT expected evidence"};method.SetDefinition(new(part.Id,null,null,bom.Id,null,4,0,4,0,new(2026,1,1),new(2027,1,1),0,100,true,"Phantom",[]));
  var operation=new EngineeringOperation{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Version=18,TargetId=method.Id,Status="WaitingForReferences",ExpectedVersion=17};method.ReleaseOperationId=operation.Id;db.AddRange(family,method,operation);await db.SaveChangesAsync();var business=JsonSerializer.Serialize(new{family.Version,Method=method,Operation=operation});
  var expected=await expectedBuilder.BuildAsync(dataset);check(expected.RowCount==250&&expected.RowCount!=reader.Values.Count,"Expected count is own semantic rows, not publisher union/facet/delta fact count");
  check(reader.RequestedTypes.SetEquals(roles.Select(x=>x.EventType)),"Expected construction consumes exactly twelve typed publisher contracts, no cached MethodReadiness/master history");
  using var provider=new ServiceCollection().AddSingleton<IModuleStore<EngineeringModule>>(store).AddSingleton<IProjectionExecutionContext>(context).BuildServiceProvider();
  foreach(var fact in reader.Values.OrderBy(x=>x.Origin).ThenBy(x=>x.Position).ThenBy(x=>x.Alias,StringComparer.Ordinal))
  {
   var role=roles.Single(x=>x.EventType==fact.Message.GetType());var source=dataset.Sources.Single(x=>x.SourceAlias==fact.Alias);var scopeCompany=(Guid)fact.Message.GetType().GetProperty("CompanyId")!.GetValue(fact.Message)!;
   context.Current=new(bindings.ConsumerOwner,tenant,scopeCompany,generation,ProjectionExecutionKind.StandbyReplay,bindings.OperationId,bindings.ClaimNumber,false,fact.Origin==ProjectionFactOrigin.PostFreezeDelta?null:new(fact.Seal,source.Publisher,fact.Position,fact.Message.EventId,source.ContractName,fact.Hash,fact.Origin==ProjectionFactOrigin.DerivedFrozen?ProjectionImportKind.DerivedReconciliation:ProjectionImportKind.AuthoritativeFrozen));
   var handler=ActivatorUtilities.CreateInstance(provider,role.HandlerType);await (Task)role.HandlerType.GetMethod("HandleAsync")!.Invoke(handler,[fact.Message,CancellationToken.None])!;
  }
  ProjectionExecutionScope ReadScope()=>new(bindings.ConsumerOwner,tenant,Guid.Empty,generation,ProjectionExecutionKind.DerivedExportReconciliation,bindings.OperationId,bindings.ClaimNumber,true);
  context.Current=ReadScope();var actual=await actualReader.ReadAsync(bindings);check(actual==expected,"Independent expected source recipes match actual pure-shadow twelve-role mappings and facets");check(strict.Queries>=3,"Actual Company/Id GUID keyset pages beyond100 without truncation");
  check(JsonSerializer.Serialize(new{family.Version,Method=method,Operation=operation})==business&&store.Events.Count==0,"Canonical build/read and all standby facts leave method/operations/ECO/publication untouched");
  var tombstoned=db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==part.Id);check(!tombstoned.IsActive&&tombstoned.SnapshotJson==JsonSerializer.Serialize(tombstone),"Expected/actual retain original ordinary equal-clock tombstone envelope");
  var bomRow=db.Set<EngineeringReference>().Single(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==bom.Id);check(!bomRow.IsActive&&bomRow.SourceVersion==9&&bomRow.ReleaseSnapshotSourceVersion==4&&bomRow.SnapshotJson==JsonSerializer.Serialize(bom),"Expected/actual preserve independent original release4 pins/12.5 economics after retirement9");
  // Wrong generation and foreign tenant rows must never enter actual evidence.
  db.Add(new EngineeringReference{Id=Guid.NewGuid(),TenantId=Guid.NewGuid(),CompanyId=company,GenerationId=generation,Kind="Foreign",SourceVersion=999,SnapshotJson="{}"});db.Add(new EngineeringReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,GenerationId=Guid.NewGuid(),Kind="Old",SourceVersion=999,SnapshotJson="{}"});await db.SaveChangesAsync();check(await actualReader.ReadAsync(bindings)==expected,"Actual reader excludes all old-generation/foreign-tenant garbage");
  async Task Reject(Func<Task> action,string reason){var caught=false;try{await action();}catch(Exception error)when(error is InvalidOperationException or JsonException or OperationCanceledException){caught=true;}check(caught,reason);}
  foreach(var scope in new ProjectionExecutionScope?[]{null,ReadScope()with{Owner="Wrong"},ReadScope()with{TenantId=Guid.NewGuid()},ReadScope()with{CompanyId=company},ReadScope()with{GenerationId=Guid.NewGuid()},ReadScope()with{OperationId=Guid.NewGuid()},ReadScope()with{ClaimNumber=8},ReadScope()with{AllCompanies=false},ReadScope()with{Kind=ProjectionExecutionKind.StandbyReplay}})
  {context.Current=scope;var before=strict.Queries;await Reject(()=>actualReader.ReadAsync(bindings),"Actual reader rejects mismatched readonly operation/tenant/generation/claim/company binding");check(before==strict.Queries,"Bad actual scope fails before own-store query");}
  context.Current=ReadScope();using(var canceled=new CancellationTokenSource()){canceled.Cancel();var before=strict.Queries;await Reject(()=>actualReader.ReadAsync(bindings,canceled.Token),"Actual cancellation rejects before own-store query");check(before==strict.Queries,"Canceled actual makes no store query");await Reject(()=>expectedBuilder.BuildAsync(dataset,canceled.Token),"Expected source cancellation propagates");}
  using(var midPage=new CancellationTokenSource()){var before=strict.Queries;strict.BeforeQuery=n=>{if(n==before+2)midPage.Cancel();};await Reject(()=>actualReader.ReadAsync(bindings,midPage.Token),"Actual cancellation after first100 rows cannot return partial canonical evidence");check(strict.Queries==before+2,"Actual mid-page cancellation stops at second keyset query");strict.BeforeQuery=null;}
  await Reject(()=>expectedBuilder.BuildAsync(dataset with{Sources=dataset.Sources.Append(new("Manufacturing.Engineering",typeof(MethodReadinessChangedV1).FullName!,"CachedReadiness")).ToArray()}),"Expected construction rejects cached current MethodReadiness publisher manifest");
  // Expected must remain invariant when actual foreign rows are corrupted; no self-count/self-hash proof.
  var saved=tombstoned.SourceVersion;tombstoned.SourceVersion=999;await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected,"Corrupt shadow999 cannot influence expected digest");check((await actualReader.ReadAsync(bindings)).Digest!=expected.Digest,"Actual semantic evidence detects poisoned highest shadow source clock999");tombstoned.SourceVersion=saved;
  var originalSnapshot=tombstoned.SnapshotJson;tombstoned.SnapshotJson="{}";await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected,"Missing shadow source JSON cannot influence expected digest");await Reject(()=>actualReader.ReadAsync(bindings),"Actual missing original source audit is unknown, never fabricated from localObservedAt");tombstoned.SnapshotJson=originalSnapshot;await db.SaveChangesAsync();
  bomRow.ReleaseSnapshotSourceVersion=999;await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected&&(await actualReader.ReadAsync(bindings)).Digest!=expected.Digest,"Independent source release clock corruption detected without changing expected");bomRow.ReleaseSnapshotSourceVersion=4;
  var releasedSnapshot=bomRow.SnapshotJson;bomRow.SnapshotJson="{}";await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected&&(await actualReader.ReadAsync(bindings)).Digest!=expected.Digest,"Dropped immutable executable envelope/pins/12.5 economics changes actual, never expected");bomRow.SnapshotJson=releasedSnapshot;
  tombstoned.IsActive=true;await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected&&(await actualReader.ReadAsync(bindings)).Digest!=expected.Digest,"Corrupted retirement eligibility changes actual, not source expectation");tombstoned.IsActive=false;
  var extraMessage=(PartChangedV1)SealedCorrectionAssertions.Create(typeof(PartChangedV1),tenant,company);var extra=new EngineeringReference{Id=extraMessage.Id,TenantId=tenant,CompanyId=company,GenerationId=generation,Kind="Part",SourceVersion=4,IsActive=true,SnapshotJson=JsonSerializer.Serialize(extraMessage)};db.Add(extra);await db.SaveChangesAsync();check(await expectedBuilder.BuildAsync(dataset)==expected&&(await actualReader.ReadAsync(bindings)).RowCount==expected.RowCount+1,"Extra owned shadow row cannot invent expected publisher evidence");db.Remove(extra);await db.SaveChangesAsync();
  var observed=bomRow.ObservedAt;var created=bomRow.CreatedBy;bomRow.ObservedAt=DateTimeOffset.UtcNow.AddYears(20);bomRow.CreatedBy=Guid.NewGuid();await db.SaveChangesAsync();check(await actualReader.ReadAsync(bindings)==expected,"Canonical actual omits localObservedAt/createdactor/own receipts and audit delivery metadata");bomRow.ObservedAt=observed;bomRow.CreatedBy=created;
  // Per-fact source provenance is validated independently, before any lower-clock/effect filtering.
  var first=reader.Values[0];foreach(var malformed in new[]{first with{Hash=new string('0',64)},first with{Seal=Guid.Empty},first with{Alias="WrongAlias"},first with{Origin=ProjectionFactOrigin.PostFreezeDelta,Seal=Guid.Empty,Position=221}})
  {reader.Values[0]=malformed;await Reject(()=>expectedBuilder.BuildAsync(dataset),"Expected rejects hash/seal/alias/unbounded delta publisher evidence");}reader.Values[0]=first;
  var conflict=delta with{EventId=Guid.NewGuid(),Name="Conflicting same-active source"};reader.Add(conflict,ProjectionFactOrigin.PostFreezeDelta,105); // Existing selected state is inactive: attempted revival is deliberately ignored.
  check(await expectedBuilder.BuildAsync(dataset)==expected,"Expected never revives ordinary tombstone from same-clock unsealed active source");reader.Values.RemoveAt(reader.Values.Count-1);
  var other=reader.Values.Select(x=>x.Message).OfType<PartChangedV1>().First(x=>x.Id!=part.Id&&x.IsActive);reader.Add(other with{EventId=Guid.NewGuid(),Name="Same-active conflict"},ProjectionFactOrigin.PostFreezeDelta,106);await Reject(()=>expectedBuilder.BuildAsync(dataset),"Expected rejects generic same-active conflicting unsealed delta");reader.Values.RemoveAt(reader.Values.Count-1);
  check(await expectedBuilder.BuildAsync(dataset)==expected&&await actualReader.ReadAsync(bindings)==expected,"Final restored expected/actual source evidence equality");check(strict.Mutations==0&&JsonSerializer.Serialize(new{family.Version,Method=method,Operation=operation})==business&&store.Events.Count==0,"All canonical scope/corruption checks have no business/operation/outbox effects");
 }
 private sealed record Entry(IIntegrationEvent Message,ProjectionFactOrigin Origin,long Position,string Alias,Guid Seal,string Hash);
 private sealed class Facts(ProjectionFactDataset expected):IFrozenProjectionFactReader
 {
  internal List<Entry> Values{get;}=[];internal HashSet<Type> RequestedTypes{get;}=[];
  internal void Add(IIntegrationEvent message,ProjectionFactOrigin origin,long position){var source=EngineeringExpectedProjectionBuilder.Sources.Single(x=>x.ContractName==message.GetType().FullName);Values.Add(new(message,origin,position,source.SourceAlias,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid(),Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message,message.GetType())))));}
  public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[EnumeratorCancellation]CancellationToken ct=default)where T:class
  {
   if(dataset.Binding!=expected.Binding)throw new InvalidOperationException("Test sealed source binding mismatch.");RequestedTypes.Add(typeof(T));await Task.CompletedTask;
   foreach(var fact in Values.Where(x=>x.Message.GetType()==typeof(T))){ct.ThrowIfCancellationRequested();yield return new((T)(object)fact.Message,fact.Origin,fact.Position,fact.Alias,fact.Seal,fact.Hash);}
  }
 }
 private sealed class ReadStore(VerificationDb db):IModuleStore<EngineeringModule>
 {
  internal int Queries{get;private set;}internal int Mutations{get;private set;}internal Action<int>? BeforeQuery{get;set;}
  public IQueryable<T> Query<T>()where T:class{if(typeof(T)!=typeof(EngineeringReference))throw new InvalidOperationException("Canonical actual reader queried business/foreign/receipt data.");Queries++;BeforeQuery?.Invoke(Queries);return db.Set<T>();}
  public void Add<T>(T entity)where T:class{Mutations++;throw new InvalidOperationException("Canonical mutation.");}public void Remove<T>(T entity)where T:class{Mutations++;throw new InvalidOperationException("Canonical mutation.");}public Task SaveChangesAsync(CancellationToken ct=default){Mutations++;throw new InvalidOperationException("Canonical mutation.");}public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Mutations++;throw new InvalidOperationException("Canonical publication.");}public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Mutations++;throw new InvalidOperationException("Canonical own transaction.");}
 }
}
