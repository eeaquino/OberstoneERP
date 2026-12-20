using OberstoneERP.Modules.Inventory.Items.Queries;
using OberstoneERP.Modules.Inventory.Items.Commands;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace InventoryItemsVerification;
internal static class SqliteVerification
{
    private static int passed;
    private static void Check(bool condition,string name){if(!condition)throw new Exception(name);passed++;Console.WriteLine("PASS SQLite "+name);}
    private static DefaultHttpContext Http(long? version=null){var http=new DefaultHttpContext();if(version.HasValue)http.Request.Headers.IfMatch=$"\"{version}\"";return http;}
    private static async Task Error(Func<Task> run,int expected,string name){try{await run();throw new Exception("Expected API failure: "+name);}catch(ApiException ex){Check(ex.Status==expected,name);}}
    public static async Task Run()
    {
        using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();var options=new DbContextOptionsBuilder<ItemsDb>().UseSqlite(connection).Options;
        using(var init=new ItemsDb(options))await init.Database.EnsureCreatedAsync();
        var scope=new SqlScope();Guid groupId;var uom=Guid.NewGuid();var currency=Guid.NewGuid();
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);
            await new ItemsBootstrapReferenceHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,Id=currency,Kind="Currency",Version=1,Code="USD",Name="Dollar",IsActive=true});
            await new ItemsScopeReferenceHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=scope.CompanyId,Kind="Company",Version=1,Code="CO",Name="Company",IsActive=true,CurrencyId=currency});
            await new ItemsInventoryReferenceHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=Guid.Empty,Id=uom,Kind="Uom",Version=1,Code="H",Name="Hour",IsActive=true,UomClass=1,DecimalPlaces=4});
            groupId=(await new CreatePartGroupHandler(store, scope, service).CreateAsync(new("SERV","Services"), default)).Id;
            Check(db.Set<ItemReference>().Count()==3,"publisher scope/UOM/currency facts persist only locally");
            Check(db.Set<ItemReference>().Single(x=>x.Kind=="Company").CurrencyId==currency,"company authoritative currency linkage persisted");
            Check(db.Set<ItemReference>().Single(x=>x.Kind=="Currency").CompanyId==Guid.Empty,"currency remains tenant-global");
        }
        foreach(var matrix in new[]{("Service","Service"),("Purchased","Service"),("Purchased","NonStock")})
        {
            using var db=new ItemsDb(options);var store=new SqlStore(db);var service=new PartSetupService(store,scope);var code=matrix.Item1+"-"+matrix.Item2;
            var part=await new CreatePartHandler(store, scope, service).CreateAsync(new(code,"Consulting",groupId,uom,ItemType:matrix.Item1,ProductType:matrix.Item2), default);
            Check(part.Capabilities.IsStocked==false,code+" is not stocked");Check(!part.Capabilities.RequiresInventoryCosting,code+" needs no fake inventory costing");Check(!part.Capabilities.RequiresWarehouse,code+" needs no warehouse");Check(!part.Capabilities.RequiresManufacturingMethod,code+" needs no method");Check(part.Capabilities.AccountingRoleHints.SequenceEqual(new[]{"PurchaseExpense","SalesRevenue"}),code+" exposes expense/revenue hints only");
            Check(part.Validation.Issues.All(x=>x.Field is not ("sites" or "warehouses" or "costing")),code+" no stock prerequisites in real validation");
            await Error(()=>new ActivatePartHandler(store, scope, service).ActivateAsync(part.Id,Http(part.Version),default),422,code+" exact finance evidence remains required");
            await Finance(store,scope,part.Id,part.Version,1,true);
            Check(new ValidatePartHandler(service, scope).ValidatePart(part.Id).Validation.IsReady,code+" known UOM/company/currency + finance is genuinely ready");
            var active=await new ActivatePartHandler(store, scope, service).ActivateAsync(part.Id,Http(part.Version),default);
            Check(active.SetupStatus=="Active",code+" synchronous activation persists");Check(db.Set<ItemWarehouse>().All(x=>x.ItemId!=part.Id),code+" creates no warehouse rows");Check(db.Set<ItemReference>().All(x=>x.Kind!="Costing"||x.PartId!=part.Id),code+" creates no costing placeholder");
            Check(db.Outbox.Where(x=>x.Kind==nameof(PartChangedV1)).Any(x=>x.Payload.Contains(part.Id.ToString())),code+" real outbox snapshot persists");
            var inactive = await new DeactivatePartHandler(store, scope, service).DeactivateAsync(
                part.Id, new(Reason: "Pause"), Http(active.Version), default);
            // Exercise the Items boundary given an exact observation, not Finance's eligibility policy.
            await Finance(store, scope, part.Id, inactive.Version, 2, true);
            var reactivated = await new ActivatePartHandler(store, scope, service).ActivateAsync(
                part.Id, Http(inactive.Version), default);
            Check(reactivated.SetupStatus == "Active" && reactivated.Version == inactive.Version + 1,
                code + " inactive part can reactivate given exact accounting evidence");
        }
        Guid pendingPartId;ActivationOperationDto pending;var stableOperation=Guid.NewGuid();
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);var part=await new CreatePartHandler(store, scope, service).CreateAsync(new("ASYNC","Durable",groupId,uom,ItemType:"Service",ProductType:"Service"), default);pendingPartId=part.Id;
            pending=await service.RequestActivation(part.Id,new(stableOperation),Http(part.Version),default);
            Check(pending.Status=="WaitingForReferences","unknown finance yields durable pending, not fake success");Check(db.Set<Item>().Single(x=>x.Id==part.Id).SetupStatus==PartSetupStatus.Draft,"pending operation does not activate part");Check(pending.RequestedBy==scope.UserId,"captured requester comes from trusted scope");Check(pending.RequiredSourcePins.Any(x=>x.Kind=="Part"&&x.RequiredVersion==part.Version),"exact part source pin recorded");Check(pending.RequiredSourcePins.Any(x=>x.Kind=="Currency"&&x.Id==currency),"currency source pin recorded");Check(pending.RequiredSourcePins.Any(x=>x.Kind=="Accounting"&&x.Match=="Minimum"),"missing readiness is explicit minimum pin");Check(db.Set<ItemActivationAttempt>().Count(x=>x.OperationId==pending.Id)==1,"pending attempt audited durably");
            var replay=await service.RequestActivation(part.Id,new(stableOperation),Http(part.Version),default);Check(replay.Id==pending.Id&&replay.Version==pending.Version,"stable operation id replays same pending request");
            await Error(()=>service.RequestActivation(part.Id,new(stableOperation,Quantity:2),Http(part.Version),default),409,"operation identity rejects changed canonical request");
        }
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);var reloaded=service.GetActivationOperation(pendingPartId,pending.Id,Http());Check(reloaded.Status=="WaitingForReferences"&&reloaded.RequiredPartVersion==1,"pending status/actor/pins survive new DbContext restart");
            await Finance(store,scope,pendingPartId,1,1,true);
            store.AuthenticatedScope=scope;var globalVersions=db.Set<ItemReference>().Where(x=>x.CompanyId==Guid.Empty).ToDictionary(x=>x.Id,x=>x.Version);
            Check(service.GetActivationOperation(pendingPartId,pending.Id,Http()).Status=="WaitingForReferences","reference delivery does not falsely claim a nonexistent scheduler");
            await Error(()=>service.RetryActivation(pendingPartId,pending.Id,Http(pending.Version+99),default),412,"retry enforces operation ETag");
            var completed=await service.RetryActivation(pendingPartId,pending.Id,Http(pending.Version),default);Check(completed.Status=="Succeeded"&&completed.ResultPartVersion==2,"explicit retry stages actual part transition");Check(db.Set<Item>().Single(x=>x.Id==pendingPartId).ModifiedBy==scope.UserId,"completion audits captured actor, not fake background claims");Check(completed.ObservedSourcePins.Any(x=>x.Kind=="Accounting"&&x.ObservedVersion==1),"completion stores actual resolved source vector");Check(db.Set<ItemActivationAttempt>().Count(x=>x.OperationId==pending.Id)==2,"retry/completion attempt audit is durable");
            Check(db.Set<ItemReference>().Where(x=>x.CompanyId==Guid.Empty).ToList().All(x=>globalVersions[x.Id]==x.Version),"HTTP activation completion never mutates tenant-global reference rows");
            await Error(()=>store.WriteAsync(async token=>{db.Set<ItemReference>().Single(x=>x.Id==currency).Version++;await store.SaveChangesAsync(token);return true;}),403,"strict authenticated company guard still rejects tenant-global mutation");
            var outboxBefore=db.Outbox.Count();var second=await service.RetryActivation(pendingPartId,pending.Id,Http(completed.Version),default);Check(second.ResultPartVersion==2&&db.Outbox.Count()==outboxBefore,"terminal retry never stages duplicate business/outbox effect");var replay=await service.RequestActivation(pendingPartId,new(stableOperation),Http(1),default);Check(replay.Status=="Succeeded"&&replay.Id==pending.Id,"canonical operation replay accepts original captured part ETag after success");
        }
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);
            var p=await new CreatePartHandler(store, scope, service).CreateAsync(new("CANCEL","Cancel",groupId,uom,ItemType:"Service",ProductType:"Service"), default);var op=await service.RequestActivation(p.Id,new(),Http(1),default);op=await service.CancelActivation(p.Id,op.Id,new(Reason:"No longer requested"),Http(op.Version),default);Check(op.Status=="Canceled"&&op.CanceledBy==scope.UserId,"cancellation is terminal and actor-audited");Check(db.Set<Item>().Single(x=>x.Id==p.Id).SetupStatus==PartSetupStatus.Draft,"cancellation never modifies target setup");await Error(()=>service.CancelActivation(p.Id,op.Id,new(Reason:"Again"),Http(op.Version),default),409,"terminal cancellation cannot be repeated as a new state change");
            var changed=await new CreatePartHandler(store, scope, service).CreateAsync(new("SUPER","Supersede",groupId,uom,ItemType:"Service",ProductType:"Service"), default);var old=await service.RequestActivation(changed.Id,new(),Http(1),default);await new UpdatePartHandler(store, scope, service).UpdateAsync(changed.Id,new("SUPER","Changed after approval",groupId,uom,ItemType:"Service",ProductType:"Service"),Http(1),default);old=await service.RetryActivation(changed.Id,old.Id,Http(old.Version),default);Check(old.Status=="Superseded","changed part rejects captured stale activation approval");Check(db.Set<Item>().Single(x=>x.Id==changed.Id).SetupStatus==PartSetupStatus.Draft,"superseded operation cannot mutate newer part");
            var timeout=await new CreatePartHandler(store, scope, service).CreateAsync(new("TIMEOUT","Timeout",groupId,uom,ItemType:"Service",ProductType:"Service"), default);var timed=await service.RequestActivation(timeout.Id,new(),Http(1),default);db.Set<ItemActivationOperation>().Single(x=>x.Id==timed.Id).Deadline=DateTimeOffset.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();timed=await service.RetryActivation(timeout.Id,timed.Id,Http(timed.Version),default);Check(timed.Status=="TimedOut","expired stored window becomes terminal on explicit retry");Check(db.Set<Item>().Single(x=>x.Id==timeout.Id).Version==1,"timeout makes no part/outbox activation mutation");
            var structurallyInvalid=await new CreatePartHandler(store, scope, service).CreateAsync(new("STOCK","Unconfigured stock",groupId,uom), default);var count=db.Set<ItemActivationOperation>().Count();await Error(()=>service.RequestActivation(structurallyInvalid.Id,new(),Http(1),default),422,"missing owned stocked-site/warehouse setup is structural 422, not pending fiction");Check(db.Set<ItemActivationOperation>().Count()==count,"structural rejection persists no operation");
            await Error(()=>new CreatePartHandler(store, scope, service).CreateAsync(new("TRACKED-SERVICE","Bad",groupId,uom,ItemType:"Service",ProductType:"Service",SerialTracking:"SerialAtReceipt"), default),422,"service inventory tracking is rejected");
        }
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);var beforeParts=db.Set<Item>().Count();var beforeOutbox=db.Outbox.Count();store.FailPublish=true;
            try{await new CreatePartHandler(store, scope, service).CreateAsync(new("ROLLBACK","Rollback",groupId,uom,ItemType:"Service",ProductType:"Service"), default);throw new Exception("Expected outbox failure");}catch(InjectedOutboxFailure){}
            Check(db.Set<Item>().Count()==beforeParts,"real SQLite transaction rolls back part insert after outbox failure");Check(db.Outbox.Count()==beforeOutbox,"real SQLite transaction rolls back outbox alongside part");
        }
        using(var db=new ItemsDb(options))
        {
            var service=new PartSetupService(new SqlStore(db),scope with{CompanyId=Guid.NewGuid()});await Error(()=>{service.GetActivationOperation(pendingPartId,pending.Id,Http());return Task.CompletedTask;},404,"operation poll hides actual foreign company identity");
        }
        await VerifyActiveBarcodes(options, scope, groupId, uom);
        await VerifyAuthorityAndCurrency(options,scope,groupId,uom);
        await VerifyEcos(options,scope,groupId,uom);
        Check(passed>=50,"at least fifty SQLite-backed checks exercised");Console.WriteLine($"Inventory.Items SQLite verification complete: {passed} passed; disposable in-memory DB only.");
    }
    private static async Task VerifyActiveBarcodes(DbContextOptions<ItemsDb> options, SqlScope scope, Guid groupId, Guid uom)
    {
        using var db = new ItemsDb(options);
        var store = new SqlStore(db);
        var service = new PartSetupService(store, scope);
        var part = await new CreatePartHandler(store, scope, service).CreateAsync(
            new("BAR-SVC", "Consulting", groupId, uom, ItemType: "Service", ProductType: "Service"), default);
        await Finance(store, scope, part.Id, part.Version, 1, true);
        var active = await new ActivatePartHandler(store, scope, service).ActivateAsync(part.Id, Http(part.Version), default);
        var validate = new ValidatePartHandler(service, scope);
        // Activation itself advanced the parent; make the barcode write the only cause of lag.
        await Finance(store, scope, part.Id, active.Version, 2, true);
        Check(validate.ValidatePart(part.Id).Validation.IsReady, "Active service ready before barcode write");

        Item Parent() => db.Set<Item>().AsNoTracking().Single(x => x.Id == part.Id);
        ItemBarcode Row() => db.Set<ItemBarcode>().AsNoTracking().Single(x => x.ItemId == part.Id);
        var before = db.Outbox.Select(x => x.Id).ToHashSet();
        void CheckSnapshot(long expectedVersion, string operation)
        {
            var envelope = db.Outbox.AsNoTracking().AsEnumerable().Single(x => !before.Contains(x.Id));
            var snapshot = JsonSerializer.Deserialize<PartChangedV1>(envelope.Payload)!;
            Check(envelope.Kind == nameof(PartChangedV1) && snapshot.Id == part.Id && snapshot.Version == expectedVersion
                && snapshot.SetupStatus == "Active" && snapshot.IsActive, operation + " publishes one Active part snapshot");
            before.Add(envelope.Id);
        }

        var create = new CreatePartBarcodeHandler(store, scope, service);
        var update = new UpdatePartBarcodeHandler(store, scope, service);
        var body = new BarcodeSave("CONSULT-H", Quantity: 1, UomId: uom);
        var barcode = await create.CreateAsync(part.Id, body, Http(active.Version), default);
        var parent = Parent();
        Check(parent.SetupStatus == PartSetupStatus.Active, "barcode creation retains Active service parent");
        Check(parent.Version == active.Version + 1 && barcode.Version == 1 && Row().Id == barcode.Id && Row().Version == 1,
            "barcode creation advances parent once and starts independent row version");
        CheckSnapshot(parent.Version, "barcode creation");
        var lookup = new GetPartByBarcodeHandler(scope, service);
        var pending = lookup.Get(body.Barcode);
        var lag = pending.Part.Validation;
        Check(!lag.IsReady && lag.Issues.Any(x => x.Field == "accounting" && x.Code == "ReferenceNotReady"),
            "barcode parent bump makes prior Finance evidence stale without demotion");
        Check(!pending.IsSelectable && pending.Part.SetupStatus == "Active" && pending.Barcode.Validation.IsReady,
            "barcode lookup finds Active service but blocks selection while Finance evidence lags");
        await Finance(store, scope, part.Id, parent.Version, 3, true);
        var ready = lookup.Get(body.Barcode);
        Check(ready.Part.Validation.IsReady && ready.Part.Version == parent.Version && ready.Part.SetupStatus == "Active",
            "fresh Finance evidence restores readiness without reactivation");
        Check(ready.IsSelectable && ready.Part.Id == part.Id && ready.Barcode.Id == barcode.Id,
            "barcode lookup makes the matching Active service selectable with fresh evidence");

        var edited = await update.UpdateAsync(part.Id, barcode.Id, body with { Quantity = 2 }, Http(barcode.Version), default);
        var changed = Parent();
        var row = Row();
        Check(changed.SetupStatus == PartSetupStatus.Active && changed.Version == parent.Version + 1,
            "barcode edit retains Active parent and advances it once");
        Check(row.Id == barcode.Id && row.Quantity == 2 && row.Version == barcode.Version + 1 && edited.Version == row.Version,
            "barcode edit uses and advances independent row version");
        CheckSnapshot(changed.Version, "barcode edit");

        await Error(() => update.UpdateAsync(part.Id, barcode.Id, body with { UomId = Guid.NewGuid() }, Http(row.Version), default),
            422, "Active parent rejects unknown barcode UOM");
        Check(Parent().Version == changed.Version && Row().Version == row.Version && Row().UomId == uom && db.Outbox.Count() == before.Count,
            "invalid UOM leaves barcode, parent and outbox unchanged");

        store.FailPublish = true;
        try
        {
            await update.UpdateAsync(part.Id, barcode.Id, body, Http(row.Version), default);
            throw new Exception("Expected failed barcode publication");
        }
        catch (InjectedOutboxFailure) { }
        var rolledBack = Row();
        Check(rolledBack.Version == row.Version && rolledBack.Quantity == row.Quantity && Parent().Version == changed.Version
            && Parent().SetupStatus == PartSetupStatus.Active && db.Outbox.Count() == before.Count,
            "failed publication rolls back barcode edit and parent bump together");
    }

    private static async Task VerifyAuthorityAndCurrency(DbContextOptions<ItemsDb> options,SqlScope scope,Guid groupId,Guid uom)
    {
        using var db=new ItemsDb(options);var store=new SqlStore(db);var service=new PartSetupService(store,scope);var p=await new CreatePartHandler(store, scope, service).CreateAsync(new("SOURCE-PROOF","Source proofs",groupId,uom,ItemType:"Service",ProductType:"Service"), default);
        await new ItemsAccountingReadinessHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=p.Id,Version=1,PartSourceVersion=p.Version,IsReady=true,EffectiveDate=DateOnly.FromDateTime(DateTime.UtcNow)});
        Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"legacy boolean-only readiness never certifies service classification/currency");await Finance(store,scope,p.Id,p.Version,2,true);Check(new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"exact stamped role/class/company/currency vector restores genuine readiness");
        var proof=db.Set<ItemReference>().Single(x=>x.Kind=="Accounting"&&x.Id==p.Id);proof.Code="Manufactured";await db.SaveChangesAsync();Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"misclassified positive Finance certificate cannot grant service activation");await Finance(store,scope,p.Id,p.Version,3,true);proof=db.Set<ItemReference>().Single(x=>x.Kind=="Accounting"&&x.Id==p.Id);proof.RequiredRolesJson="[]";await db.SaveChangesAsync();Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"missing expense/revenue role certification cannot be replaced by IsReady true");await Finance(store,scope,p.Id,p.Version,4,true);
        proof=db.Set<ItemReference>().Single(x=>x.Kind=="Accounting"&&x.Id==p.Id);proof.CurrencySourceVersion=99;await db.SaveChangesAsync();Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"base-currency source version must match actual observed authority");await Finance(store,scope,p.Id,p.Version,5,true);proof=db.Set<ItemReference>().Single(x=>x.Kind=="Accounting"&&x.Id==p.Id);proof.CompanySourceVersion=99;await db.SaveChangesAsync();Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"company source version must match actual observed authority");await Finance(store,scope,p.Id,p.Version,6,true);
        var company=db.Set<ItemReference>().Single(x=>x.Kind=="Company"&&x.Id==scope.CompanyId);var currency=db.Set<ItemReference>().Single(x=>x.Kind=="Currency"&&x.Id==company.CurrencyId);currency.IsActive=false;await db.SaveChangesAsync();Check(!new ValidatePartHandler(service, scope).ValidatePart(p.Id).Validation.IsReady,"inactive authoritative currency blocks services with no stock cost policy");var beforeInactive=db.Set<ItemActivationOperation>().Count();try{await service.RequestActivation(p.Id,new(),Http(1),default);throw new Exception("Expected known inactive currency structural error");}catch(ApiException e){Check(e.Status==422&&e.Code=="InactiveReference","known inactive currency is structural 422, never pending");}Check(db.Set<ItemActivationOperation>().Count()==beforeInactive,"known inactive source persists no pending operation");currency=db.Set<ItemReference>().Single(x=>x.Kind=="Currency"&&x.Id==company.CurrencyId);currency.IsActive=true;await db.SaveChangesAsync();
        var inactiveGroup=await new CreatePartGroupHandler(store, scope, service).CreateAsync(new("INACTIVE","Inactive",IsActive:false), default);var inactivePart=await new CreatePartHandler(store, scope, service).CreateAsync(new("INACTIVE-GROUP","Inactive group",inactiveGroup.Id,uom,ItemType:"Service",ProductType:"Service"), default);try{await service.RequestActivation(inactivePart.Id,new(),Http(1),default);throw new Exception("Expected inactive group");}catch(ApiException e){Check(e.Status==422&&e.Code=="InactiveReference","known inactive owned group is structural, not missing downstream facts");}
        var stock=await new CreatePartHandler(store, scope, service).CreateAsync(new("AMBIGUOUS-COST","Ambiguous cost",groupId,uom), default);for(var i=0;i<2;i++)store.Add(new ItemReference{Id=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Kind="Costing",PartId=stock.Id,SourceVersion=1,IsReady=true,PartSourceVersion=stock.Version});await db.SaveChangesAsync();try{await service.RequestActivation(stock.Id,new(),Http(1),default);throw new Exception("Expected ambiguous cost policy");}catch(ApiException e){Check(e.Status==422&&e.Code=="AmbiguousCostPolicy","known ambiguous inventory costing is structural 422, never indefinite pending");}
        var op=await service.RequestActivation(p.Id,new(EffectiveDate:DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),Http(1),default);Check(op.Status=="Pending"&&db.Set<Item>().Single(x=>x.Id==p.Id).SetupStatus==PartSetupStatus.Draft,"future effective date never activates early despite ready facts");
        var unauthorized=new PartSetupService(store,scope with{DeniedPermissions=["Inventory.Items.Activate"]});await Error(()=>unauthorized.RetryActivation(p.Id,op.Id,Http(op.Version),default),403,"explicit retry requires current caller command permission");
        var differentActor=new PartSetupService(store,scope with{UserId=Guid.NewGuid(),DeniedPermissions=["Inventory.Items.Activation.Manage"]});await Error(()=>differentActor.RetryActivation(p.Id,op.Id,Http(op.Version),default),403,"non-manager cannot reuse another requester's durable activation grant");await service.CancelActivation(p.Id,op.Id,new(Reason:"Date test completed"),Http(op.Version),default);
        var pinned=await new CreatePartHandler(store, scope, service).CreateAsync(new("PIN-CHANGE","Pin change",groupId,uom,ItemType:"Service",ProductType:"Service"), default);var waiting=await service.RequestActivation(pinned.Id,new(),Http(1),default);await new UpdatePartGroupHandler(store, scope, service).UpdateAsync(groupId,new("SERV","Changed source group"),Http(db.Set<ItemGroup>().Single(x=>x.Id==groupId).Version),default);await Finance(store,scope,pinned.Id,1,1,true);var superseded=await service.RetryActivation(pinned.Id,waiting.Id,Http(waiting.Version),default);Check(superseded.Status=="Superseded","changed captured catalog/master source cannot silently retarget pending approval");Check(db.Set<Item>().Single(x=>x.Id==pinned.Id).Version==1,"source supersession preserves the original unactivated target");
    }
    private static async Task VerifyEcos(DbContextOptions<ItemsDb> options,SqlScope scope,Guid groupId,Guid uom)
    {
        ChangeImplementationRequestedV2 Envelope(RevisionDto revision,EngineeringChangeActionV2 action,string? reason=null)
        {
            var id=Guid.NewGuid();var command=new ChangeCommandV2(Guid.NewGuid(),"Inventory.Items","PartRevision",revision.Id,revision.Version,action,reason);
            return new(){TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=id,Version=1,OperationId=Guid.NewGuid(),CorrelationId=Guid.NewGuid(),ApprovedChangeVersion=7,RequestedBy=scope.UserId,ApprovedBy=Guid.NewGuid(),ApprovedAt=DateTimeOffset.UtcNow.AddSeconds(-1),Deadline=DateTimeOffset.UtcNow.AddHours(1),ApprovedPayloadDigest=ChangeExecutionProtocolV2.Digest(scope.TenantId,scope.CompanyId,id,[command]),CapturedPermissions=ChangeExecutionProtocolV2.RequiredPermissions([command]),Commands=[command]};
        }
        async Task<RevisionDto> Revision(SqlStore store, PartSetupService service, string code, Guid unit)
        {
            var part=await new CreatePartHandler(store, scope, service).CreateAsync(new(code,code,groupId,unit,ItemType:"Service",ProductType:"Service"), default);var revision=await new CreatePartRevisionHandler(store, scope, service).CreateAsync(part.Id,new("A","Immutable approved spec",DateOnly.FromDateTime(DateTime.UtcNow)),Http(part.Version),default);revision=await new SubmitPartRevisionHandler(store, scope, service).SubmitAsync(part.Id,revision.Id,new(),Http(revision.Version),default);return await new ApprovePartRevisionHandler(store, scope, service).ApproveAsync(part.Id,revision.Id,new(),Http(revision.Version),default);
        }
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);var handler=new ItemsEngineeringChangeRequestHandler(store);var revision=await Revision(store, service,"ECO-RELEASE",uom);var request=Envelope(revision,EngineeringChangeActionV2.Release);await handler.HandleAsync(request);
            var execution=db.Set<ItemRevisionChangeExecution>().Single(x=>x.OperationId==request.OperationId);Check(execution.Status=="Succeeded","ECO typed approved Release stages actual owned revision");Check(db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).Status==RevisionStatus.Released,"ECO never acknowledges success before actual target release");Check(db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).ReleasedBy==request.RequestedBy,"ECO release audits stored trusted requested actor without HTTP impersonation");
            var ack=JsonSerializer.Deserialize<ItemChangeImplementationConfirmedV2>(db.Outbox.OrderBy(x=>x.Id).Last(x=>x.Kind==nameof(ItemChangeImplementationConfirmedV2)).Payload)!;Check(ack.CommandDigest==ChangeExecutionProtocolV2.CommandDigest(scope.TenantId,scope.CompanyId,request.Id,request.Commands[0]),"own publisher ACK contains canonical immutable command digest");Check(ack.AuthorityDigest==ChangeExecutionProtocolV2.AuthorityDigest(request),"own publisher ACK contains exact approval/delegation authority digest");Check(ack.ResultVersion==revision.Version+1&&ack.ResultTargetId==revision.Id,"ACK proves actual result target/version, not request receipt");
            var actualVersion=db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).Version;await handler.HandleAsync(request with{EventId=Guid.NewGuid(),Timestamp=DateTimeOffset.UtcNow,Version=2});Check(db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).Version==actualVersion,"new-event duplicate ECO retry replays receipt without target mutation");Check(db.Set<ItemRevisionChangeExecution>().Count(x=>x.OperationId==request.OperationId)==1,"operation/line logical receipt remains singular under duplicate delivery");
            try{await handler.HandleAsync(request with{EventId=Guid.NewGuid(),ApprovedBy=Guid.NewGuid()});throw new Exception("Expected authority fork rejection");}catch(InvalidOperationException){Check(true,"changed approver cannot replace a terminal authority receipt");}Check(db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).Version==actualVersion,"authority fork rollback leaves actual target unchanged");
            var released=new GetPartRevisionHandler(service, scope).GetRevision(revision.PartId, revision.Id);var obsolete=Envelope(released,EngineeringChangeActionV2.Obsolete,"Superseded design");await handler.HandleAsync(obsolete);Check(db.Set<ItemRevision>().Single(x=>x.Id==revision.Id).Status==RevisionStatus.Obsolete,"ECO typed Obsolete executes actual owned transition");Check(db.Set<RevisionTransition>().Any(x=>x.RevisionId==revision.Id&&x.ToStatus=="Obsolete"&&x.Reason=="Superseded design"),"ECO destructive action records approved reason in owner audit");
            var wrong=await Revision(store, service,"ECO-STALE",uom);var stale=Envelope(wrong,EngineeringChangeActionV2.Release);await new ReturnToDraftPartRevisionHandler(store, scope, service).ReturnToDraftAsync(wrong.PartId,wrong.Id,new(Reason:"Correction"),Http(wrong.Version),default);await handler.HandleAsync(stale);Check(db.Set<ItemRevisionChangeExecution>().Single(x=>x.OperationId==stale.OperationId).ErrorCode=="VersionConflict","stale approved target version is rejected, never silently retargeted");Check(db.Set<ItemRevision>().Single(x=>x.Id==wrong.Id).Status==RevisionStatus.Draft,"stale ECO leaves corrected target draft untouched");
            var auth=await Revision(store, service,"ECO-AUTH",uom);var unauthenticated=Envelope(auth,EngineeringChangeActionV2.Release) with{CapturedPermissions=[]};try{await handler.HandleAsync(unauthenticated);throw new Exception("Expected missing captured grant rejection");}catch(ArgumentException){Check(true,"missing captured exact owner permission rejects before mutation");}Check(!db.Set<ItemRevisionChangeExecution>().Any(x=>x.OperationId==unauthenticated.OperationId),"invalid authorization envelope creates no receipt or owner ACK");
            var foreign=Envelope(auth,EngineeringChangeActionV2.Release) with{CompanyId=Guid.NewGuid()};foreign=foreign with{ApprovedPayloadDigest=ChangeExecutionProtocolV2.Digest(foreign.TenantId,foreign.CompanyId,foreign.Id,foreign.Commands)};await handler.HandleAsync(foreign);Check(db.Set<ItemRevisionChangeExecution>().Single(x=>x.OperationId==foreign.OperationId).Status=="Rejected","actual foreign company target identity cannot be executed");Check(db.Set<ItemRevision>().Single(x=>x.Id==auth.Id).Status==RevisionStatus.Approved,"cross-company ECO cannot alter real target");
            var failed=await Revision(store, service,"ECO-ATOMIC",uom);var failedRequest=Envelope(failed,EngineeringChangeActionV2.Release);store.FailPublish=true;try{await handler.HandleAsync(failedRequest);throw new Exception("Expected owner outbox failure");}catch(InjectedOutboxFailure){}store.FailPublish=false;Check(db.Set<ItemRevision>().Single(x=>x.Id==failed.Id).Status==RevisionStatus.Approved,"real SQLite rollback reverses ECO target save on later outbox failure");Check(!db.Set<ItemRevisionChangeExecution>().Any(x=>x.OperationId==failedRequest.OperationId),"failed transaction rolls back execution receipt and confirmation as well");
        }
        var unknownUom=Guid.NewGuid();Guid executionId;long executionVersion;Guid targetId;ChangeImplementationRequestedV2 waiting;
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);var revision=await Revision(store, service,"ECO-WAIT",unknownUom);targetId=revision.Id;waiting=Envelope(revision,EngineeringChangeActionV2.Release);await new ItemsEngineeringChangeRequestHandler(store).HandleAsync(waiting);var op=db.Set<ItemRevisionChangeExecution>().Single(x=>x.OperationId==waiting.OperationId);executionId=op.Id;executionVersion=op.Version;
            Check(op.Status=="WaitingForReferences","missing downstream UOM evidence yields durable ECO waiting, not fake implementation");Check(db.Set<ItemRevision>().Single(x=>x.Id==targetId).Status==RevisionStatus.Approved,"ECO waiting leaves actual approved specification immutable");
            var ack=JsonSerializer.Deserialize<ItemChangeImplementationConfirmedV2>(db.Outbox.OrderBy(x=>x.Id).Last(x=>x.Kind==nameof(ItemChangeImplementationConfirmedV2)).Payload)!;Check(ack.Status==ChangeExecutionStatusV2.WaitingForReferences&&ack.ResultVersion==null,"waiting ACK does not invent target/result version");
        }
        using(var db=new ItemsDb(options))
        {
            var store=new SqlStore(db);var service=new PartSetupService(store,scope);Check(service.GetRevisionChangeOperation(executionId,Http()).Status=="WaitingForReferences","ECO receipt survives actual new-DbContext restart");await new ItemsInventoryReferenceHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,Id=unknownUom,CompanyId=Guid.Empty,Kind="Uom",Version=1,Code="DAY",Name="Day",IsActive=true,UomClass=1,DecimalPlaces=4});var complete=await service.RetryRevisionChangeOperation(executionId,Http(executionVersion),default);Check(complete.Status=="Succeeded","explicit owner retry consumes late facts and stages real revision release");Check(db.Set<ItemRevision>().Single(x=>x.Id==targetId).Status==RevisionStatus.Released,"resumed ECO completion corresponds to actual persisted target");Check(db.Set<ItemRevisionChangeExecution>().Single(x=>x.Id==executionId).ApprovalBindingDigest==ChangeExecutionProtocolV2.AuthorityDigest(waiting),"restart/retry preserves original actor/approval/deadline authority");
        }
    }
    private static Task Finance(SqlStore store,SqlScope scope,Guid partId,long partVersion,long sourceVersion,bool ready)
    {
        var part=store.Query<Item>().Single(x=>x.Id==partId);var company=store.Query<ItemReference>().Single(x=>x.Kind=="Company"&&x.Id==scope.CompanyId);var currency=store.Query<ItemReference>().Single(x=>x.Kind=="Currency"&&x.Id==company.CurrencyId);
        return new ItemsAccountingReadinessHandler(store).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=scope.TenantId,CompanyId=scope.CompanyId,Id=partId,Version=sourceVersion,PartSourceVersion=partVersion,PartTypeSourceVersion=partVersion,ItemType=part.ItemType.ToString(),ProductType=part.ProductType.ToString(),CompanySourceVersion=company.SourceVersion,BaseCurrencyId=currency.Id,BaseCurrencySourceVersion=currency.SourceVersion,RequiredRoles=["PurchaseExpense","SalesRevenue"],IsReady=ready,EffectiveDate=DateOnly.FromDateTime(DateTime.UtcNow)});
    }
    internal sealed record SqlScope : IRequestScope
    {
        public Guid TenantId{get;init;}=Guid.NewGuid();public Guid CompanyId{get;init;}=Guid.NewGuid();public Guid UserId{get;init;}=Guid.NewGuid();public string[] DeniedPermissions{get;init;}=[];public bool HasPermission(string permission)=>!DeniedPermissions.Contains(permission,StringComparer.Ordinal);
    }
    internal sealed class Envelope{public Guid Id{get;set;}public string Kind{get;set;}="";public string Payload{get;set;}="";}
    internal sealed class ItemsDb(DbContextOptions<ItemsDb> options):DbContext(options)
    {
        public DbSet<Envelope> Outbox=>Set<Envelope>();
        protected override void OnModelCreating(ModelBuilder b)
        {
            b.ApplyConfiguration(new ItemGroupConfiguration());b.ApplyConfiguration(new ItemConfiguration());b.ApplyConfiguration(new ItemRevisionConfiguration());b.ApplyConfiguration(new ItemSiteConfiguration());b.ApplyConfiguration(new ItemWarehouseConfiguration());b.ApplyConfiguration(new ItemBarcodeConfiguration());b.ApplyConfiguration(new ItemAlternativeConfiguration());b.AddInventoryItemsSetupEntities();b.Entity<Envelope>().ToTable("TestOnly_Outbox").HasKey(x=>x.Id);
        }
    }
    internal sealed class InjectedOutboxFailure:Exception { }
    internal sealed class SqlStore(ItemsDb db):IModuleStore<InventoryItemsModule>
    {
        public bool FailPublish{get;set;}
        public SqlScope? AuthenticatedScope{get;set;}
        private void EnforcePendingWrites()
        {
            if(AuthenticatedScope==null)return;
            foreach(var entry in db.ChangeTracker.Entries().Where(x=>x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                if(entry.Entity is Envelope)continue;
                var tenant=entry.Entity is SetupEntity setup?setup.TenantId:entry.Entity is BaseEntity master?master.TenantId:AuthenticatedScope.TenantId;
                var company=entry.Entity is SetupEntity scoped?scoped.CompanyId:entry.Property("CompanyId").Metadata.ClrType==typeof(Guid)?(Guid)entry.Property("CompanyId").CurrentValue!:AuthenticatedScope.CompanyId;
                if(entry.Entity is Envelope)continue;
                if(tenant!=AuthenticatedScope.TenantId||company!=AuthenticatedScope.CompanyId)throw new ApiException(403,"CrossCompanyWrite","Requested record is outside authenticated company.");
            }
        }
        public IQueryable<T> Query<T>()where T:class=>db.Set<T>();public void Add<T>(T entity)where T:class=>db.Add(entity);public void Remove<T>(T entity)where T:class=>db.Remove(entity);
        public async Task<R> WriteAsync<R>(Func<CancellationToken,Task<R>> action,CancellationToken ct=default)
        {
            if(db.Database.CurrentTransaction!=null)return await action(ct);
            await using var transaction=await db.Database.BeginTransactionAsync(ct);try{var result=await action(ct);EnforcePendingWrites();await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);return result;}catch{await transaction.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}
        }
        public Task SaveChangesAsync(CancellationToken ct=default){EnforcePendingWrites();return db.SaveChangesAsync(ct);}
        public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("Outbox publication requires transaction.");if(FailPublish)throw new InjectedOutboxFailure();db.Outbox.Add(new(){Id=message.EventId,Kind=message.GetType().Name,Payload=JsonSerializer.Serialize(message,message.GetType())});return Task.CompletedTask;}
    }
}
