using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

internal static class EqualityVerification
{
    internal static async Task Run(ItemsDb db, Store store, Guid tenant, Guid company, Guid epoch, Action<bool,string> check)
    {
        var ctx=new Execution();
        ProjectionExecutionScope Bind(IIntegrationEvent fact,ProjectionImportKind kind=ProjectionImportKind.AuthoritativeFrozen)
        {
            var type=fact.GetType();var companyId=(Guid)type.GetProperty("CompanyId")!.GetValue(fact)!;
            return new("Inventory.Items",tenant,companyId,epoch,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),7,false,
                new(Guid.NewGuid(),type.Assembly.GetName().Name!.Replace(".Contracts",""),1,fact.EventId,type.FullName!,
                    Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact,type))),kind));
        }
        ItemReference Ref(Guid id)=>db.Set<ItemReference>().Single(x=>x.Id==id&&x.GenerationId==epoch);
        ItemMethodReference Method(Guid id)=>db.Set<ItemMethodReference>().Single(x=>x.Id==id&&x.GenerationId==epoch);
        async Task Correction(IIntegrationEvent fact,Func<Task> deliver,Action damage,Func<bool> restored,string label,ProjectionImportKind kind=ProjectionImportKind.AuthoritativeFrozen)
        {
            var auth=Bind(fact,kind);ctx.Current=auth with{Import=null};await deliver();damage();await db.SaveChangesAsync();
            await deliver();check(!restored(),label+" plain standby equal delivery remains a no-op");
            ctx.Current=auth;await deliver();check(restored(),label+" authenticated actual-message equal import corrects foreign row");
        }
        var site=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=5,Kind="Site",Code="CANON",Name="canonical",IsActive=true};
        await Correction(site,()=>new ItemsScopeReferenceHandler(store,ctx).HandleAsync(site),()=>Ref(site.Id).Name="damaged",()=>Ref(site.Id).Name==site.Name,"Scope");
        var good=Bind(site);
        foreach(var invalid in new[]{
            good with{Import=good.Import! with{FactEventId=Guid.NewGuid()}},
            good with{Import=good.Import! with{CanonicalPayloadHash=new string('0',64)}},
            good with{Import=good.Import! with{ContractName=typeof(BootstrapReferenceChangedV1).FullName!}},
            good with{Import=good.Import! with{SourceOwner="Manufacturing.Engineering"}},
            good with{Import=good.Import! with{ExportId=Guid.Empty}},
            good with{Import=good.Import! with{FactOrdinal=-1}},
            good with{ClaimNumber=0},good with{OperationId=Guid.Empty},good with{Kind=ProjectionExecutionKind.CurrentEvent},good with{AllCompanies=true}})
        {
            Ref(site.Id).Name="damaged";await db.SaveChangesAsync();ctx.Current=invalid;
            await new ItemsScopeReferenceHandler(store,ctx).HandleAsync(site);
            check(Ref(site.Id).Name=="damaged","invalid provenance/scope cannot enable equal correction");
        }
        ctx.Current=good;
        var substituted=site with{Name="not-sealed"};await new ItemsScopeReferenceHandler(store,ctx).HandleAsync(substituted);
        check(Ref(site.Id).Name=="damaged","actual payload substitution is rejected despite matching event ID");
        var older=site with{Version=4,Name="older"};ctx.Current=Bind(older);await new ItemsScopeReferenceHandler(store,ctx).HandleAsync(older);
        check(Ref(site.Id).Name=="damaged"&&Ref(site.Id).SourceVersion==5,"authenticated import can never roll a source clock backward");
        ctx.Current=good;await new ItemsScopeReferenceHandler(store,ctx).HandleAsync(site);
        var legacy=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Kind="Site",Code="L",Name="live",IsActive=true,Version=2};
        await new ItemsScopeReferenceHandler(store).HandleAsync(legacy);await new ItemsScopeReferenceHandler(store).HandleAsync(legacy with{Name="replacement"});
        check(db.Set<ItemReference>().Single(x=>x.Id==legacy.Id).Name=="live","optional null live context retains strict equal-version no-op");
        var currency=new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,Id=Guid.NewGuid(),Version=3,Kind="Currency",Code="USD",Name="Dollar",IsActive=true};
        await Correction(currency,()=>new ItemsBootstrapReferenceHandler(store,ctx).HandleAsync(currency),()=>Ref(currency.Id).Name="damaged",()=>Ref(currency.Id).Name==currency.Name,"Bootstrap");
        var uom=new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Version=3,Kind="Uom",Code="EA",Name="Each",IsActive=true};
        await Correction(uom,()=>new ItemsInventoryReferenceHandler(store,ctx).HandleAsync(uom),()=>Ref(uom.Id).Name="damaged",()=>Ref(uom.Id).Name==uom.Name,"Inventory");
        var accounting=new PartAccountingReadinessChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=8,IsReady=true,EffectiveDate=new(2030,1,1)};
        await Correction(accounting,()=>new ItemsAccountingReadinessHandler(store,ctx).HandleAsync(accounting),()=>Ref(accounting.Id).IsReady=false,()=>Ref(accounting.Id).IsReady,"Accounting derived",ProjectionImportKind.DerivedReconciliation);
        var costing=new CostReadinessChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=8,IsReady=true,PartId=Guid.NewGuid(),PartSourceVersion=7,PolicyId=Guid.NewGuid(),PolicyVersion=2,CostingMethod="AverageCosting",CurrencyId=Guid.NewGuid()};
        await Correction(costing,()=>new ItemsCostReadinessHandler(store,ctx).HandleAsync(costing),()=>Ref(costing.Id).IsReady=false,()=>Ref(costing.Id).IsReady,"Costing derived",ProjectionImportKind.DerivedReconciliation);
        var part=Guid.NewGuid();var method=Guid.NewGuid();
        var release=new ManufacturingMethodReleasedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=method,Version=4,PartId=part,MethodId=Guid.NewGuid(),Code="M",ProductionPolicy="Manufactured",PartSourceVersion=6,BomVersionId=Guid.NewGuid(),BomSourceVersion=3,RoutingVersionId=Guid.NewGuid(),RoutingSourceVersion=2,OutputUomId=uom.Id,OutputBaseQuantity=2,OutputToPartBaseFactor=1,EffectiveFrom=new(2030,1,1)};
        await Correction(release,()=>new ItemsMethodReleasedHandler(store,ctx).HandleAsync(release),()=>Method(method).OutputBaseQuantity=99,()=>Method(method).OutputBaseQuantity==2,"Method release");
        var readiness=new MethodReadinessChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=method,Version=11,PartId=part,PartSourceVersion=6,IsReady=true};
        await Correction(readiness,()=>new ItemsMethodReadinessHandler(store,ctx).HandleAsync(readiness),()=>Method(method).IsReady=false,()=>Method(method).IsReady,"Method readiness derived",ProjectionImportKind.DerivedReconciliation);
        var retire=new ManufacturingMethodObsoletedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=method,Version=14,PartId=part,Reason="Obsolete"};
        await Correction(retire,()=>new ItemsMethodRetiredHandler(store,ctx).HandleAsync(retire),()=>{Method(method).IsRetired=false;Method(method).IsActive=true;},()=>Method(method).IsRetired&&!Method(method).IsActive,"Method retirement");
        Method(method).OutputBaseQuantity=99;Method(method).IsRetired=false;Method(method).IsActive=true;await db.SaveChangesAsync();ctx.Current=Bind(release);await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(release);
        check(Method(method).OutputBaseQuantity==2&&Method(method).IsRetired&&!Method(method).IsActive&&Method(method).RetirementSourceVersion==14&&Method(method).ReadinessSourceVersion==11,"equal release corrects economics without reviving newer tombstone or touching facet clocks");
        var oldRelease=release with{Version=3,OutputBaseQuantity=50};ctx.Current=Bind(oldRelease);await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(oldRelease);
        check(Method(method).OutputBaseQuantity==2&&Method(method).ReleaseSourceVersion==4,"authenticated older method release always ignored");
        var invalidEconomics=release with{OutputBaseQuantity=0};ctx.Current=Bind(invalidEconomics);
        try{await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(invalidEconomics);throw new Exception("Invalid canonical economics accepted");}catch(InvalidOperationException){check(Method(method).OutputBaseQuantity==2,"seal cannot make incomplete release economics executable");}
        var invalidPins=release with{BomSourceVersion=0};ctx.Current=Bind(invalidPins);
        try{await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(invalidPins);throw new Exception("Missing canonical pins accepted");}catch(InvalidOperationException){check(Method(method).BomSourceVersion==3,"equal canonical release requires original positive source pins");}
        var changedBinding=release with{RevisionId=Guid.NewGuid(),RevisionSourceVersion=1};ctx.Current=Bind(changedBinding);
        try{await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(changedBinding);throw new Exception("Changed release binding accepted");}catch(InvalidOperationException){check(Method(method).RevisionId==null,"canonical equal release cannot retarget immutable revision binding");}
        check(store.Outgoing==0,"all authenticated corrections remain projection-only without outgoing effects");
    }
}
