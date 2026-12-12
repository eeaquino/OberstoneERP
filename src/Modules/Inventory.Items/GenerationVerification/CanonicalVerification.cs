using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;

internal static class CanonicalVerification
{
    internal static async Task Run(Action<bool,string> check)
    {
        using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        using var db=new ItemsDb(new DbContextOptionsBuilder<ItemsDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
        var store=new Store(db);var ctx=new Execution();var tenant=Guid.NewGuid();var company=Guid.NewGuid();var other=Guid.NewGuid();var epoch=Guid.NewGuid();var operation=Guid.NewGuid();
        var binding=new ProjectionDatasetBinding(Guid.NewGuid(),operation,tenant,epoch,new string('A',64),120,"Inventory.Items",new string('B',64),7);
        var dataset=new ProjectionFactDataset(binding,InventoryItemsExpectedProjectionBuilder.Sources,100,1);var reader=new Facts();var stamp=new DateTimeOffset(2030,1,1,0,0,0,TimeSpan.Zero);
        var site=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=3,Kind="Site",Code="S",Name="Site",IsActive=true};reader.Add(site,"Scope",1);
        for(var i=0;i<124;i++)reader.Add(site with{EventId=Guid.NewGuid(),Id=Guid.NewGuid(),CompanyId=i%2==0?company:other,Code="P"+i},"Scope",i+2);
        var currency=new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,Id=Guid.NewGuid(),Version=4,Kind="Currency",Code="USD",Name="Dollar",IsActive=true};reader.Add(currency,"Bootstrap",1);
        var uom=new InventoryReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Version=5,Kind="Uom",Code="EA",Name="Each",IsActive=true,UomClass=0,DecimalPlaces=4};reader.Add(uom,"Inventory",1);
        var part=Guid.NewGuid();
        var accounting=new PartAccountingReadinessChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=6,IsReady=true,PartSourceVersion=8,PartTypeSourceVersion=8,ItemType="Manufactured",ProductType="Stock",CompanySourceVersion=3,BaseCurrencyId=currency.Id,BaseCurrencySourceVersion=4,RequiredRoles=["InventoryAsset"],EffectiveDate=new(2030,1,1)};reader.Add(accounting,"AccountingReadiness",1,ProjectionFactOrigin.DerivedFrozen);
        var cost=new CostReadinessChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=6,PartId=part,PartSourceVersion=8,PolicyId=Guid.NewGuid(),PolicyVersion=2,CostingMethod="StandardCosting",CurrencyId=currency.Id,IsReady=true,IsActive=true,EffectiveFrom=new(2030,1,1)};reader.Add(cost,"CostReadiness",1,ProjectionFactOrigin.DerivedFrozen);
        var release=new ManufacturingMethodReleasedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=company,Id=Guid.NewGuid(),Version=4,PartId=part,MethodId=Guid.NewGuid(),Code="M",ProductionPolicy="Manufactured",PartSourceVersion=8,BomVersionId=Guid.NewGuid(),BomSourceVersion=2,RoutingVersionId=Guid.NewGuid(),RoutingSourceVersion=3,OutputUomId=uom.Id,OutputBaseQuantity=2,OutputToPartBaseFactor=1,IsDefault=true,EffectiveFrom=new(2030,1,1)};reader.Add(release,"MethodRelease",1);
        var readiness=new MethodReadinessChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp.AddMinutes(1),TenantId=tenant,CompanyId=company,Id=release.Id,Version=10,PartId=part,PartSourceVersion=8,IsReady=true,Evidence=[new("Part",part,8,8,stamp)]};reader.Add(readiness,"MethodReadiness",1,ProjectionFactOrigin.DerivedFrozen);
        var retired=new ManufacturingMethodObsoletedV1{EventId=Guid.NewGuid(),Timestamp=stamp.AddMinutes(2),TenantId=tenant,CompanyId=company,Id=release.Id,Version=14,PartId=part,Reason="Obsolete"};reader.Add(retired,"MethodRetirement",111,ProjectionFactOrigin.PostFreezeDelta);
        reader.Add(site with{EventId=Guid.NewGuid(),Timestamp=stamp.AddMinutes(2),Version=9,IsActive=false,IsDeleted=true},"Scope",110,ProjectionFactOrigin.PostFreezeDelta);
        var expectedBuilder=new InventoryItemsExpectedProjectionBuilder(reader);var expected=await expectedBuilder.BuildAsync(dataset);
        check(store.Writes==0,"expected recipes read frozen facts without store/handler/cache access");
        foreach(var item in reader.All.OrderBy(x=>x.Origin).ThenBy(x=>x.Position))
        {
            var m=item.Message;var co=(Guid)m.GetType().GetProperty("CompanyId")!.GetValue(m)!;
            ctx.Current=new("Inventory.Items",tenant,co,epoch,ProjectionExecutionKind.StandbyReplay,operation,7,false,item.Origin==ProjectionFactOrigin.PostFreezeDelta?null:
                new(Guid.NewGuid(),m.GetType().Assembly.GetName().Name!.Replace(".Contracts",""),item.Position,m.EventId,m.GetType().FullName!,item.Digest,item.Origin==ProjectionFactOrigin.DerivedFrozen?ProjectionImportKind.DerivedReconciliation:ProjectionImportKind.AuthoritativeFrozen));
            switch(m)
            {
                case ScopeReferenceChangedV1 x:await new ItemsScopeReferenceHandler(store,ctx).HandleAsync(x);break;
                case BootstrapReferenceChangedV1 x:await new ItemsBootstrapReferenceHandler(store,ctx).HandleAsync(x);break;
                case InventoryReferenceChangedV1 x:await new ItemsInventoryReferenceHandler(store,ctx).HandleAsync(x);break;
                case PartAccountingReadinessChangedV1 x:await new ItemsAccountingReadinessHandler(store,ctx).HandleAsync(x);break;
                case CostReadinessChangedV1 x:await new ItemsCostReadinessHandler(store,ctx).HandleAsync(x);break;
                case ManufacturingMethodReleasedV1 x:await new ItemsMethodReleasedHandler(store,ctx).HandleAsync(x);break;
                case MethodReadinessChangedV1 x:await new ItemsMethodReadinessHandler(store,ctx).HandleAsync(x);break;
                case ManufacturingMethodObsoletedV1 x:await new ItemsMethodRetiredHandler(store,ctx).HandleAsync(x);break;
            }
        }
        ctx.Current=new("Inventory.Items",tenant,Guid.Empty,epoch,ProjectionExecutionKind.DerivedExportReconciliation,operation,7,true);
        var actualReader=new InventoryItemsActualProjectionReader(store,ctx);var actual=await actualReader.ReadAsync(binding);
        check(actual==expected&&actual.RowCount==130,"independent eight typed recipes equal real handler shadow rows across companies/global0 and >100 keyset");
        db.Add(new ItemReference{Id=site.Id,TenantId=tenant,CompanyId=company,GenerationId=ProjectionGenerations.Legacy,Kind="Site",SourceVersion=999,Name="corrupt-old",ObservedAt=stamp});await db.SaveChangesAsync();
        check(await actualReader.ReadAsync(binding)==expected&&await expectedBuilder.BuildAsync(dataset)==expected,"corrupted old generation cache is ignored by expected and actual new epoch");
        var reference=db.Set<ItemReference>().Single(x=>x.Id==site.Id&&x.GenerationId==epoch);var method=db.Set<ItemMethodReference>().Single(x=>x.Id==release.Id);
        async Task Damage(object row,Action action,string name)
        {
            var entry=db.Entry(row);var saved=entry.CurrentValues.Clone();action();await db.SaveChangesAsync();var mismatch=false;
            try{mismatch=await actualReader.ReadAsync(binding)!=expected;}catch(InvalidOperationException){mismatch=true;}catch(JsonException){mismatch=true;}
            check(mismatch,"actual detects "+name);check(await expectedBuilder.BuildAsync(dataset)==expected,"independent expected unchanged after "+name);
            entry.CurrentValues.SetValues(saved);await db.SaveChangesAsync();
        }
        await Damage(reference,()=>reference.SourceVersion=999,"version999 corruption");
        await Damage(reference,()=>reference.Name="wrong","reference scalar corruption");
        await Damage(reference,()=>reference.IsActive=true,"reference tombstone corruption");
        await Damage(reference,()=>reference.ObservedAt=stamp.AddDays(1),"source audit corruption");
        var account=db.Set<ItemReference>().Single(x=>x.Id==accounting.Id);
        await Damage(account,()=>account.RequiredRolesJson="[\"wrong\"]","roles JSON corruption");
        await Damage(account,()=>account.CompanySourceVersion=999,"readiness source pin corruption");
        await Damage(method,()=>method.ReleaseSourceVersion=999,"method release clock corruption");
        await Damage(method,()=>method.ReadinessSourceVersion=999,"method readiness clock corruption");
        await Damage(method,()=>method.RetirementSourceVersion=999,"method retirement clock corruption");
        await Damage(method,()=>method.OutputBaseQuantity=999,"immutable released economics corruption");
        await Damage(method,()=>method.HasReleasedSnapshot=false,"released specification availability corruption");
        await Damage(method,()=>{method.IsRetired=false;method.IsActive=true;},"damaged retirement eligibility flag");
        await Damage(method,()=>method.ReadinessEvidenceJson="[{\"bad\":true}]","method evidence JSON corruption");
        await Damage(method,()=>method.ReleasedPartSourceVersion=999,"original release source pins corruption");
        await Damage(method,()=>method.ReleaseSourceTimestamp=stamp.AddDays(2),"release source audit corruption");
        var extra=new ItemReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=other,GenerationId=epoch,Kind="Site",SourceVersion=1,ObservedAt=stamp};db.Add(extra);await db.SaveChangesAsync();
        check(await actualReader.ReadAsync(binding)!=expected&&await expectedBuilder.BuildAsync(dataset)==expected,"extra foreign projection row cannot self-certify expected count");db.Remove(extra);await db.SaveChangesAsync();
        db.Remove(reference);await db.SaveChangesAsync();check(await actualReader.ReadAsync(binding)!=expected&&await expectedBuilder.BuildAsync(dataset)==expected,"dropped foreign row detected independently");db.Add(reference);await db.SaveChangesAsync();
        check(await actualReader.ReadAsync(binding)==expected,"restored canonical actual matches unchanged source expectation");
        ctx.Current=ctx.Current with{AllCompanies=false};try{await actualReader.ReadAsync(binding);throw new Exception("Bad actual scope accepted");}catch(InvalidOperationException){check(true,"actual reader rejects missing trusted all-company scope");}ctx.Current=ctx.Current with{AllCompanies=true};
        using var cancelled=new CancellationTokenSource();cancelled.Cancel();
        try{await actualReader.ReadAsync(binding,cancelled.Token);throw new Exception("Actual cancellation ignored");}catch(OperationCanceledException){check(true,"actual keyset reader observes cancellation");}
        try{await expectedBuilder.BuildAsync(dataset,cancelled.Token);throw new Exception("Expected cancellation ignored");}catch(OperationCanceledException){check(true,"expected frozen typed reader observes cancellation");}
        var bad=new Facts();bad.Add(accounting,"AccountingReadiness",1);try{await new InventoryItemsExpectedProjectionBuilder(bad).BuildAsync(dataset);throw new Exception("Raw readiness accepted");}catch(InvalidOperationException){check(true,"raw-old readiness cannot impersonate authoritative expected source");}
        var unbounded=new Facts();unbounded.Add(site,"Scope",100,ProjectionFactOrigin.PostFreezeDelta);try{await new InventoryItemsExpectedProjectionBuilder(unbounded).BuildAsync(dataset);throw new Exception("Old delta accepted");}catch(InvalidOperationException){check(true,"delta must be strictly postfreeze and bounded by dataset head");}
        var wrongAlias=new Facts();wrongAlias.Add(site,"Bootstrap",1);try{await new InventoryItemsExpectedProjectionBuilder(wrongAlias).BuildAsync(dataset);throw new Exception("Wrong alias accepted");}catch(InvalidOperationException){check(true,"typed expected reader binds closed publisher aliases");}
        check(store.Outgoing==0,"expected/actual canonical evidence reports no outgoing effects or log progress");
    }
    internal sealed record Item(IIntegrationEvent Message,string Alias,ProjectionFactOrigin Origin,long Position,Guid Seal,string Digest);
    internal sealed class Facts:IFrozenProjectionFactReader
    {
        internal List<Item> All=[];
        internal void Add<T>(T fact,string alias,long position,ProjectionFactOrigin origin=ProjectionFactOrigin.AuthoritativeFrozen)where T:class,IIntegrationEvent=>All.Add(new(fact,alias,origin,position,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid(),Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact)))));
        public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[System.Runtime.CompilerServices.EnumeratorCancellation]CancellationToken ct=default)where T:class
        {foreach(var item in All.Where(x=>x.Message is T)){ct.ThrowIfCancellationRequested();yield return new((T)(object)item.Message,item.Origin,item.Position,item.Alias,item.Seal,item.Digest);}await Task.CompletedTask;}
    }
}
