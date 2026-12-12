using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.ChartOfAccounts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;

internal static class CanonicalChartChecks
{
    public static async Task<int> Run()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        await using var db=new OwnerDb(new DbContextOptionsBuilder<OwnerDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
        var tenant=Guid.NewGuid();var generation=Guid.NewGuid();var companies=new[]{Guid.NewGuid(),Guid.NewGuid()};var stamp=new DateTimeOffset(2025,6,7,8,9,10,TimeSpan.Zero);
        var binding=new ProjectionDatasetBinding(Guid.NewGuid(),Guid.NewGuid(),tenant,generation,new string('A',64),25,"Finance.ChartOfAccounts",new string('B',64),3);
        var dataset=new ProjectionFactDataset(binding,ChartExpectedProjectionBuilder.Sources,20,17);
        var facts=new FactReader();
        void Add<T>(T fact,ProjectionFactOrigin origin,long position,string alias)where T:class=>facts.Add(new FrozenProjectionFact<T>(fact,origin,position,alias,origin==ProjectionFactOrigin.PostFreezeDelta?Guid.Empty:Guid.NewGuid(),Hash(fact)));
        var currencies=new List<BootstrapReferenceChangedV1>();var sites=new List<ScopeReferenceChangedV1>();
        for(var i=0;i<105;i++)
        {
            var fact=new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=Guid.Empty,Id=Guid.NewGuid(),Version=3,Kind="Currency",Code=$"C{i:D3}",Name=$"Currency {i}",IsActive=i%4!=0,IsDeleted=i%11==0,Symbol="$",DecimalPlaces=2,Locale="en-US",TimeZoneId="UTC"};currencies.Add(fact);Add(fact,ProjectionFactOrigin.AuthoritativeFrozen,i,"Currency");
        }
        for(var i=0;i<2;i++)
        {
            var fact=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[i],Id=companies[i],Version=3,Kind="Company",Code=$"CO{i}",Name=$"Company {i}",IsActive=true,CurrencyId=currencies[i].Id,TimeZoneId="UTC"};Add(fact,ProjectionFactOrigin.AuthoritativeFrozen,i,"Scope");
        }
        for(var i=0;i<205;i++)
        {
            var fact=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),Timestamp=stamp,TenantId=tenant,CompanyId=companies[i%2],Id=Guid.NewGuid(),Version=3,Kind="Site",Code=$"S{i:D3}",Name=$"Site {i}",IsActive=i%4!=0,IsDeleted=i%11==0,TimeZoneId="UTC"};sites.Add(fact);Add(fact,ProjectionFactOrigin.AuthoritativeFrozen,i+2,"Scope");
        }
        var derivedCurrency=currencies[0] with{EventId=Guid.NewGuid(),Code="DERIVED",IsActive=true,IsDeleted=false};Add(derivedCurrency,ProjectionFactOrigin.DerivedFrozen,0,"Currency");
        var derivedSite=sites[0] with{EventId=Guid.NewGuid(),IsActive=true,IsDeleted=true};Add(derivedSite,ProjectionFactOrigin.DerivedFrozen,0,"Scope");
        var deltaCurrency=derivedCurrency with{EventId=Guid.NewGuid(),Timestamp=stamp.AddHours(1),Version=4,Code="DELTA",Name="Delta currency"};Add(deltaCurrency,ProjectionFactOrigin.PostFreezeDelta,21,"Currency");
        var staleCurrency=currencies[1] with{EventId=Guid.NewGuid(),Timestamp=stamp.AddHours(2),Version=2,Code="STALE"};Add(staleCurrency,ProjectionFactOrigin.PostFreezeDelta,22,"Currency");
        var deltaSite=sites[1] with{EventId=Guid.NewGuid(),Timestamp=stamp.AddHours(1),Version=4,Code="DELTA-SITE",IsActive=false};Add(deltaSite,ProjectionFactOrigin.PostFreezeDelta,23,"Scope");
        var sameDelta=sites[2] with{EventId=Guid.NewGuid()};Add(sameDelta,ProjectionFactOrigin.PostFreezeDelta,24,"Scope");
        var expectedBuilder=new ChartExpectedProjectionBuilder(facts);var expected=await expectedBuilder.BuildAsync(dataset);
        var context=new Execution();var writer=new Store<FinanceChartOfAccountsModule>(db);var currencyHandler=new ChartCurrencyReferenceHandler(writer,context);var scopeHandler=new ChartScopeReferenceHandler(writer,context);
        var business=new Account{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[0],CurrencyId=currencies[0].Id,AccountNumber="OWN",Name="Own business",Version=19};db.Add(business);await db.SaveChangesAsync();
        async Task Apply<T>(FrozenProjectionFact<T> entry)where T:class,IIntegrationEvent
        {
            var company=entry.Fact switch{BootstrapReferenceChangedV1 m=>m.CompanyId,ScopeReferenceChangedV1 m=>m.CompanyId,_=>throw new Exception("Wrong fixture type")};
            var import=entry.Origin==ProjectionFactOrigin.PostFreezeDelta?null:new ProjectionImportProvenance(entry.SealId,"Finance.Common",entry.Position,entry.Fact.EventId,typeof(T).FullName!,entry.PayloadDigest,entry.Origin==ProjectionFactOrigin.AuthoritativeFrozen?ProjectionImportKind.AuthoritativeFrozen:ProjectionImportKind.DerivedReconciliation);
            context.Current=new("Finance.ChartOfAccounts",tenant,company,generation,ProjectionExecutionKind.StandbyReplay,binding.OperationId,binding.ClaimNumber,false,import);
            if(entry.Fact is BootstrapReferenceChangedV1 currency)await currencyHandler.HandleAsync(currency);else if(entry.Fact is ScopeReferenceChangedV1 scope)await scopeHandler.HandleAsync(scope);
        }
        foreach(var entry in facts.Currency)await Apply(entry);foreach(var entry in facts.Scope)await Apply(entry);
        db.ChangeTracker.Clear();
        db.Add(new ChartCurrencyReference{Id=currencies[0].Id,TenantId=tenant,CompanyId=Guid.Empty,GenerationId=ProjectionGenerations.Legacy,Version=100,SourceTimestamp=stamp,Code="CORRUPT-OLD",IsActive=false});
        db.Add(new ChartCurrencyReference{Id=Guid.NewGuid(),TenantId=Guid.NewGuid(),CompanyId=Guid.Empty,GenerationId=generation,Version=3,SourceTimestamp=stamp,Code="FOREIGN"});await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var readStore=new ActualStore(db);var actualReader=new ChartActualProjectionReader(readStore,context);
        ProjectionExecutionScope ReadScope()=>new("Finance.ChartOfAccounts",tenant,Guid.Empty,generation,ProjectionExecutionKind.DerivedExportReconciliation,binding.OperationId,binding.ClaimNumber,true);
        context.Current=ReadScope();var actual=await actualReader.ReadAsync(binding);
        int assertions=0;void Check(bool value,string label){if(!value)throw new Exception(label);assertions++;Console.WriteLine("PASS "+label);}
        async Task Reject(Func<Task> action,string label){try{await action();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Missing rejection: "+label);}
        Check(expected==actual&&expected.RowCount==312,"independent sealed facts exactly match two real SQLite Chart handlers across all companies");
        Check(expected.Binding==binding,"canonical evidence retains exact dataset/head/source+consumer manifest/claim binding");
        Check(readStore.Types.Count==5&&readStore.Types.All(x=>x==typeof(ChartCurrencyReference)||x==typeof(ChartScopeReference))&&readStore.Writes==0,"actual reader keysets 105+207 own rows in five bounded queries, no receipts/business/history/writes");
        Check(typeof(ChartExpectedProjectionBuilder).GetConstructors().Single().GetParameters().Select(x=>x.ParameterType).SequenceEqual(new[]{typeof(IFrozenProjectionFactReader)}),"expected builder cannot access a store or actual projection cache");
        var registrations=new ServiceCollection().AddChartOfAccountsSetup();
        Check(registrations.Any(x=>x.ServiceType==typeof(IOwnerExpectedProjectionBuilder)&&x.ImplementationType==typeof(ChartExpectedProjectionBuilder))&&registrations.Any(x=>x.ServiceType==typeof(IOwnerActualProjectionReader)&&x.ImplementationType==typeof(ChartActualProjectionReader)),"actual canonical builder and reader SPI registrations");
        Check(!registrations.Any(x=>x.ServiceType==typeof(IProjectionGenerationVerifier)||x.ServiceType==typeof(IProjectionProgressEvidenceReader)),"no fabricated generation verifier or applied-head evidence registration");
        var finalCurrency=await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id);
        Check(((IOwnerExpectedProjectionBuilder)expectedBuilder).SourceContracts.SequenceEqual(ChartExpectedProjectionBuilder.Sources),"Chart instance SPI exposes exact closed source manifest");
        Check(finalCurrency.Code=="DELTA"&&finalCurrency.Version==4&&finalCurrency.SourceTimestamp==deltaCurrency.Timestamp,"higher postfreeze source version wins after equal sealed derived correction");
        var tombstone=await db.Set<ChartScopeReference>().SingleAsync(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==sites[0].Id);
        Check(tombstone.SourceIsActive&&tombstone.IsDeleted&&!tombstone.IsActive,"negative/tombstone source identity retained separately from normalized eligibility");
        Check((await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[1].Id)).Code==currencies[1].Code,"stale bounded delta never replaces greater canonical source version");
        Check(await db.Set<Account>().Where(x=>x.Id==business.Id).Select(x=>x.Version).SingleAsync()==19&&await db.Set<Outbox>().CountAsync()==0&&writer.Published==0,"canonical reconstruction+read leaves business versions and outgoing events untouched");
        async Task Different(string label)
        {
            var observed=await actualReader.ReadAsync(binding);var independent=await expectedBuilder.BuildAsync(dataset);
            Check(observed.Digest!=expected.Digest&&independent==expected,label+" detected, independent expected evidence unchanged");
        }
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Code,"OLD-CODE"));await Different("corrupt cached code");
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Code,"DELTA").SetProperty(x=>x.Version,999L));await Different("corrupt higher stored version");
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,4L).SetProperty(x=>x.IsActive,false));await Different("corrupt eligibility state");
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.IsActive,true).SetProperty(x=>x.SourceTimestamp,stamp));await Different("corrupt source audit");
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==currencies[0].Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.SourceTimestamp,deltaCurrency.Timestamp));
        var removable=await db.Set<ChartScopeReference>().AsNoTracking().SingleAsync(x=>x.TenantId==tenant&&x.GenerationId==generation&&x.Id==sites[4].Id);db.ChangeTracker.Clear();db.Remove(removable);await db.SaveChangesAsync();db.ChangeTracker.Clear();await Different("dropped scope row");db.Add(removable);await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var extra=new ChartScopeReference{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[0],GenerationId=generation,Version=3,SourceTimestamp=stamp,Kind="Site",Code="EXTRA",Name="Extra",SourceIsActive=true,IsActive=true};db.Add(extra);await db.SaveChangesAsync();await Different("extra scope row");db.Remove(extra);await db.SaveChangesAsync();db.ChangeTracker.Clear();
        Check(await actualReader.ReadAsync(binding)==expected,"restoring semantic corruption restores exact independent equality");
        await db.Set<ChartCurrencyReference>().Where(x=>x.TenantId==tenant&&x.GenerationId==generation).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.ObservedAt,stamp.AddYears(2)).SetProperty(x=>x.ModifiedAt,stamp.AddYears(2)).SetProperty(x=>x.CreatedAt,stamp.AddYears(2)));
        Check(await actualReader.ReadAsync(binding)==expected,"local observed/audit/create clocks excluded from canonical semantics");
        foreach(var invalid in new ProjectionExecutionScope?[]{null,ReadScope() with{AllCompanies=false},ReadScope() with{CompanyId=companies[0]},ReadScope() with{Kind=ProjectionExecutionKind.StandbyReplay},ReadScope() with{GenerationId=Guid.NewGuid()},ReadScope() with{Owner="Finance.Foreign"},ReadScope() with{OperationId=Guid.NewGuid()},ReadScope() with{ClaimNumber=4}})
        {context.Current=invalid;await Reject(()=>actualReader.ReadAsync(binding),"untrusted actual canonical read scope rejected");}
        context.Current=ReadScope();
        await Reject(()=>expectedBuilder.BuildAsync(dataset with{Sources=ChartExpectedProjectionBuilder.Sources.Select(x=>x with{SourceAlias=x.SourceAlias.ToLowerInvariant()}).ToArray()}),"wrong closed source aliases rejected");
        var badHash=facts.Copy();badHash.Currency[0]=badHash.Currency[0] with{PayloadDigest=new string('0',64)};await Reject(()=>new ChartExpectedProjectionBuilder(badHash).BuildAsync(dataset),"canonical expected rejects unbound payload digest");
        var badSeal=facts.Copy();badSeal.Scope[0]=badSeal.Scope[0] with{SealId=Guid.Empty};await Reject(()=>new ChartExpectedProjectionBuilder(badSeal).BuildAsync(dataset),"canonical expected rejects unsealed authoritative evidence");
        var badOrder=facts.Copy();(badOrder.Currency[0],badOrder.Currency[1])=(badOrder.Currency[1],badOrder.Currency[0]);await Reject(()=>new ChartExpectedProjectionBuilder(badOrder).BuildAsync(dataset),"canonical expected rejects unstable phase position order");
        var outside=facts.Copy();outside.Currency[^1]=outside.Currency[^1] with{Position=26};await Reject(()=>new ChartExpectedProjectionBuilder(outside).BuildAsync(dataset),"canonical expected rejects delta outside bound head");
        var conflict=facts.Copy();var conflicting=sameDelta with{EventId=Guid.NewGuid(),Code="UNSEALED-CONFLICT"};conflict.Scope.Add(new(conflicting,ProjectionFactOrigin.PostFreezeDelta,25,"Scope",Guid.Empty,Hash(conflicting)));await Reject(()=>new ChartExpectedProjectionBuilder(conflict).BuildAsync(dataset),"same-version unsealed delta cannot force semantic correction");
        using(var cancellation=new CancellationTokenSource())
        {cancellation.Cancel();try{await actualReader.ReadAsync(binding,cancellation.Token);throw new Exception("Missing cancellation");}catch(OperationCanceledException){Check(true,"actual canonical reader honors cancellation");}try{await expectedBuilder.BuildAsync(dataset,cancellation.Token);throw new Exception("Missing cancellation");}catch(OperationCanceledException){Check(true,"independent expected builder honors cancellation");}}
        Check(readStore.Writes==0,"all canonical reads and negative probes remain read-only");
        Console.WriteLine($"Canonical Chart verification: {assertions} assertions passed; disposable SQLite only.");return assertions;
    }
    private static string Hash<T>(T fact)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact)));
    private sealed class FactReader:IFrozenProjectionFactReader
    {
        public List<FrozenProjectionFact<BootstrapReferenceChangedV1>> Currency{get;}=[];public List<FrozenProjectionFact<ScopeReferenceChangedV1>> Scope{get;}=[];
        public void Add<T>(FrozenProjectionFact<T> entry)where T:class
        {if(entry is FrozenProjectionFact<BootstrapReferenceChangedV1> currency)Currency.Add(currency);else if(entry is FrozenProjectionFact<ScopeReferenceChangedV1> scope)Scope.Add(scope);else throw new Exception("Unexpected typed source");}
        public FactReader Copy(){var copy=new FactReader();copy.Currency.AddRange(Currency);copy.Scope.AddRange(Scope);return copy;}
        public async IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset,[EnumeratorCancellation] CancellationToken ct=default)where T:class
        {
            var entries=typeof(T)==typeof(BootstrapReferenceChangedV1)?Currency.Cast<object>():typeof(T)==typeof(ScopeReferenceChangedV1)?Scope.Cast<object>():throw new Exception("Unexpected source contract");
            foreach(var entry in entries){ct.ThrowIfCancellationRequested();yield return (FrozenProjectionFact<T>)entry;}await Task.CompletedTask;
        }
    }
    private sealed class ActualStore(OwnerDb db):IModuleStore<FinanceChartOfAccountsModule>
    {
        public List<Type> Types{get;}=[];public int Writes{get;private set;}
        public IQueryable<T> Query<T>()where T:class{Types.Add(typeof(T));if(typeof(T)!=typeof(ChartCurrencyReference)&&typeof(T)!=typeof(ChartScopeReference))throw new Exception("Actual reader queried non-projection rows");return db.Set<T>();}
        public void Add<T>(T row)where T:class{Writes++;throw new Exception("Readonly");}public void Remove<T>(T row)where T:class{Writes++;throw new Exception("Readonly");}
        public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;throw new Exception("Readonly");}public Task SaveChangesAsync(CancellationToken ct=default){Writes++;throw new Exception("Readonly");}public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){Writes++;throw new Exception("Readonly");}
    }
}
