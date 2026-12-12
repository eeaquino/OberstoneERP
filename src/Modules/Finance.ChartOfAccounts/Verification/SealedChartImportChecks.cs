using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;

internal static class SealedChartImportChecks
{
    public static async Task<int> Run()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        await using var db=new OwnerDb(new DbContextOptionsBuilder<OwnerDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var currencyId=Guid.NewGuid();var siteId=Guid.NewGuid();var generation=Guid.NewGuid();
        var context=new Execution();var store=new Store<FinanceChartOfAccountsModule>(db);var currencyHandler=new ChartCurrencyReferenceHandler(store,context);var scopeHandler=new ChartScopeReferenceHandler(store,context);
        var account=new Account{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,AccountNumber="SOURCE",Name="Source",Version=17,CurrencyId=currencyId};db.Add(account);
        var currencyRow=new ChartCurrencyReference{Id=currencyId,TenantId=tenant,CompanyId=Guid.Empty,GenerationId=generation,Version=5,Code="CORRUPT",IsActive=true};
        var scopeRow=new ChartScopeReference{Id=siteId,TenantId=tenant,CompanyId=company,GenerationId=generation,Version=5,Kind="Site",IsActive=true};db.AddRange(currencyRow,scopeRow);await db.SaveChangesAsync();
        ProjectionExecutionScope Import(IIntegrationEvent fact,ProjectionImportKind kind)
        {
            var factCompany=fact switch{BootstrapReferenceChangedV1 m=>m.CompanyId,ScopeReferenceChangedV1 m=>m.CompanyId,_=>throw new Exception("Unknown fixture")};
            var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fact,fact.GetType())));
            return new("Finance.ChartOfAccounts",tenant,factCompany,generation,ProjectionExecutionKind.StandbyReplay,Guid.NewGuid(),1,false,
                new(Guid.NewGuid(),"Finance.Common",0,fact.EventId,fact.GetType().FullName!,hash,kind));
        }
        BootstrapReferenceChangedV1 Currency(bool active,string code="CANONICAL",long version=5)=>new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=currencyId,Version=version,Kind="Currency",Code=code,Name="Currency",IsActive=active,IsDeleted=!active};
        ScopeReferenceChangedV1 Site(bool active,long version=5)=>new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=siteId,Version=version,Kind="Site",Code="SITE",Name="Site",IsActive=active,IsDeleted=!active};
        int assertions=0;void Check(bool value,string label){if(!value)throw new Exception(label);assertions++;Console.WriteLine("PASS "+label);}
        foreach(var kind in new[]{ProjectionImportKind.AuthoritativeFrozen,ProjectionImportKind.DerivedReconciliation})
        {
            var active=kind==ProjectionImportKind.DerivedReconciliation;
            var currency=Currency(active,kind.ToString());context.Current=Import(currency,kind);await currencyHandler.HandleAsync(currency);await currencyHandler.HandleAsync(currency);
            Check(currencyRow.Version==5&&currencyRow.Code==kind.ToString()&&currencyRow.IsActive==active,$"sealed {kind} corrects equal-version Currency canonical fields");
            Check(await db.Set<ChartHandlerReceipt>().CountAsync(x=>x.GenerationId==generation&&x.EventId==currency.EventId)==1,$"sealed {kind} Currency fact exactly once per generation");
            var site=Site(active);context.Current=Import(site,kind);await scopeHandler.HandleAsync(site);await scopeHandler.HandleAsync(site);
            Check(scopeRow.Version==5&&scopeRow.IsActive==active,$"sealed {kind} corrects equal-version Scope canonical state");
            Check(await db.Set<ChartHandlerReceipt>().CountAsync(x=>x.GenerationId==generation&&x.EventId==site.EventId)==1,$"sealed {kind} Scope fact exactly once per generation");
        }
        var currencyCanonical=currencyRow.Code;
        foreach(var mutation in new Func<ProjectionExecutionScope,ProjectionExecutionScope>[]
        {
            s=>s with{Import=s.Import! with{CanonicalPayloadHash=new string('0',64)}},
            s=>s with{Import=s.Import! with{SourceOwner="Finance.Foreign"}},
            s=>s with{Import=s.Import! with{FactEventId=Guid.NewGuid()}},
            s=>s with{Import=s.Import! with{ContractName=typeof(ScopeReferenceChangedV1).FullName!}},
            s=>s with{Import=null},s=>s with{Kind=ProjectionExecutionKind.CurrentEvent}
        })
        {
            var fact=Currency(false,"ATTACK");context.Current=mutation(Import(fact,ProjectionImportKind.AuthoritativeFrozen));await currencyHandler.HandleAsync(fact);
            Check(currencyRow.Code==currencyCanonical&&currencyRow.IsActive,"unbound/wrong hash-sourceowner-event-contract/plainshadow/live Currency equal-version correction ignored");
        }
        foreach(var mutation in new Func<ProjectionExecutionScope,ProjectionExecutionScope>[]
        {
            s=>s with{Import=s.Import! with{CanonicalPayloadHash=new string('0',64)}},
            s=>s with{Import=s.Import! with{SourceOwner="Finance.Foreign"}},
            s=>s with{Import=s.Import! with{FactEventId=Guid.NewGuid()}},
            s=>s with{Import=s.Import! with{ContractName=typeof(BootstrapReferenceChangedV1).FullName!}},
            s=>s with{Import=null},s=>s with{Kind=ProjectionExecutionKind.CurrentEvent}
        })
        {
            var fact=Site(false);context.Current=mutation(Import(fact,ProjectionImportKind.DerivedReconciliation));await scopeHandler.HandleAsync(fact);
            Check(scopeRow.IsActive&&scopeRow.Version==5,"unbound/wrong hash-sourceowner-event-contract/plainshadow/live Scope equal-version correction ignored");
        }
        var lowerCurrency=Currency(false,"STALE",4);context.Current=Import(lowerCurrency,ProjectionImportKind.AuthoritativeFrozen);await currencyHandler.HandleAsync(lowerCurrency);
        var lowerSite=Site(false,4);context.Current=Import(lowerSite,ProjectionImportKind.DerivedReconciliation);await scopeHandler.HandleAsync(lowerSite);
        Check(currencyRow.Code==currencyCanonical&&currencyRow.Version==5&&scopeRow.IsActive&&scopeRow.Version==5,"sealed imports never override greater stored source version");
        var tampered=Currency(false,"TAMPERED");context.Current=Import(tampered,ProjectionImportKind.AuthoritativeFrozen);await currencyHandler.HandleAsync(tampered with{Code="AFTERSEAL"});
        Check(currencyRow.Code==currencyCanonical,"actual executable payload is hashed, not presumed from provenance presence");
        var sameFact=Currency(false,"SECONDGEN");context.Current=Import(sameFact,ProjectionImportKind.AuthoritativeFrozen);await currencyHandler.HandleAsync(sameFact);
        var secondGeneration=Guid.NewGuid();db.Add(new ChartCurrencyReference{Id=currencyId,TenantId=tenant,CompanyId=Guid.Empty,GenerationId=secondGeneration,Version=5,Code="BAD",IsActive=true});await db.SaveChangesAsync();
        context.Current=Import(sameFact,ProjectionImportKind.AuthoritativeFrozen) with{GenerationId=secondGeneration};await currencyHandler.HandleAsync(sameFact);await currencyHandler.HandleAsync(sameFact);
        Check(await db.Set<ChartHandlerReceipt>().CountAsync(x=>x.EventId==sameFact.EventId)==2 && (await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.GenerationId==secondGeneration)).Code=="SECONDGEN","same sealed fact receipt and correction isolated across two target epochs");
        Check(account.Version==17&&account.ModifiedAt is null&&await db.Set<Outbox>().CountAsync()==0&&store.Published==0,"all sealed shadow repairs leave business versions/audit and outgoing events unchanged");
        Console.WriteLine($"Sealed Chart import verification: {assertions} assertions passed; disposable SQLite only.");return assertions;
    }
}
