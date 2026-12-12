using System.Text.Json;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.ChartOfAccounts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Setup;

internal static class FrozenExportChecks
{
    public static async Task<int> Run()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var commands=new SourceCommands();
        await using var db = new OwnerDb(new DbContextOptionsBuilder<OwnerDb>().UseSqlite(connection).AddInterceptors(commands).Options); await db.Database.EnsureCreatedAsync();
        var tenant = Guid.NewGuid(); var otherTenant = Guid.NewGuid(); var companies = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var generation = Guid.NewGuid(); var date = new DateTime(2025, 4, 5, 6, 7, 8, DateTimeKind.Utc);
        var activeType = new AccountType { Id=Guid.NewGuid(),TenantId=tenant,Code="ASSET",Name="Assets",Category=AccountCategory.Asset,NormalBalance=BalanceSide.Debit,CreatedAt=date,Version=3 };
        var inactiveType = new AccountType { Id=Guid.NewGuid(),TenantId=tenant,Code="OLD",Name="Inactive",Category=AccountCategory.Asset,NormalBalance=BalanceSide.Debit,CreatedAt=date,Version=4,IsActive=false };
        db.AddRange(activeType,inactiveType);
        var groups = companies.Select((company,i)=>new AccountGroup{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Code="GROUP",Name="Group",CreatedAt=date,Version=7,IsActive=i==0}).ToArray();db.AddRange(groups);
        var currencies = new[] { Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid() };
        for(var i=0;i<2;i++)
        {
            db.Add(new ChartCurrencyReference{Id=currencies[i],TenantId=tenant,CompanyId=Guid.Empty,GenerationId=ProjectionGenerations.Legacy,Code="OLD",Version=8,IsActive=i==1});
            db.Add(new ChartCurrencyReference{Id=currencies[i],TenantId=tenant,CompanyId=Guid.Empty,GenerationId=generation,Code="NEW",Version=9,IsActive=i==0});
        }
        // Same ID in a company is NOT tenant-global currency evidence.
        db.Add(new ChartCurrencyReference{Id=currencies[2],TenantId=tenant,CompanyId=companies[0],GenerationId=generation,Code="WRONGSCOPE",Version=9,IsActive=true});
        for(var i=0;i<205;i++)
        {
            var deleted=i%11==0;
            db.Add(new Account{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=companies[i%2],AccountNumber=$"A{i:D4}",Name=$"Account {i}",Version=i==1?(long)int.MaxValue+10:i+10,CreatedAt=date,ModifiedAt=date.AddDays(1),DeletedAt=deleted?date.AddDays(2):null,IsDeleted=deleted,IsActive=i%7!=0,IsPostingAllowed=i%5!=0,AccountTypeId=i%13==0?inactiveType.Id:activeType.Id,AccountGroupId=i%3==0?groups[i%2].Id:null,CurrencyId=i%4==3?null:currencies[i%4],AllowedRolesJson="[\"InventoryAsset\",\"SalesRevenue\"]",OpenedDate=date.Date,ClosedDate=date.Date.AddYears(1),RequiresCostCenter=i%2==0,RequiresProfitCenter=i%3==0});
        }
        db.Add(new Account{Id=Guid.NewGuid(),TenantId=otherTenant,CompanyId=Guid.NewGuid(),AccountNumber="FOREIGN",Name="Foreign",Version=0,CreatedAt=default,AccountTypeId=Guid.NewGuid()});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var store=new FrozenStore(db);var context=new Execution();var source=new ChartFrozenReferenceExporter(store);var derived=new ChartFrozenDerivedReferenceExporter(store,context);
        var request=new FrozenExportRequest(Guid.NewGuid(),Guid.NewGuid(),tenant,source.Owner,generation,4,17);
        ProjectionExecutionScope Scope()=>new(source.Owner,tenant,Guid.Empty,generation,ProjectionExecutionKind.DerivedExportReconciliation,request.OperationId,request.ClaimNumber,true);
        int assertions=0;
        void Check(bool condition,string label){if(!condition)throw new Exception(label);assertions++;Console.WriteLine("PASS "+label);}
        async Task Reject(Func<Task> action,string label){try{await action();}catch(InvalidOperationException e) when(e.Message.StartsWith("FrozenSourceUnknown:") || e.Message=="Frozen source scope is read-only."){Check(true,label);return;}throw new Exception("Missing rejection: "+label);}
        async Task<string> Snapshot()=>JsonSerializer.Serialize(new{Accounts=await db.Set<Account>().IgnoreQueryFilters().AsNoTracking().OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Version,x.IsDeleted,x.ModifiedAt,x.DeletedAt,x.AllowedRolesJson}).ToArrayAsync(),Types=await db.Set<AccountType>().IgnoreQueryFilters().AsNoTracking().OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Version,x.ModifiedAt}).ToArrayAsync(),Groups=await db.Set<AccountGroup>().IgnoreQueryFilters().AsNoTracking().OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Version,x.ModifiedAt}).ToArrayAsync(),References=await db.Set<ChartCurrencyReference>().AsNoTracking().OrderBy(x=>x.Id).ThenBy(x=>x.GenerationId).Select(x=>new{x.Id,x.GenerationId,x.CompanyId,x.Version,x.IsActive}).ToArrayAsync(),Outbox=await db.Set<Outbox>().CountAsync()});
        var registrations=new ServiceCollection().AddChartOfAccountsSetup();
        Check(registrations.Any(x=>x.ServiceType==typeof(IFrozenReferenceExporter)&&x.ImplementationType==typeof(ChartFrozenReferenceExporter)) && registrations.Any(x=>x.ServiceType==typeof(IFrozenDerivedReferenceExporter)&&x.ImplementationType==typeof(ChartFrozenDerivedReferenceExporter)),"two distinct actual Chart exporter service registrations");
        Check(source.ContractTypes.SequenceEqual(new[]{typeof(AccountReferenceChangedV1)}) && derived.ContractTypes.SequenceEqual(source.ContractTypes),"exact owned typed Chart producer whitelist");
        Check(((IFrozenDerivedReferenceExporter)derived).ReadDependencies.SequenceEqual(new[]{new FrozenProjectionReadDependency("Finance.Common",typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!,ProjectionImportKind.AuthoritativeFrozen)}),"Chart derived SPI declares only actual new-epoch Currency input at authoritative phase");
        var before=await Snapshot();commands.Limits.Clear();var authority=new Capture();await source.ExportAsync(request,authority,default);
        Check(commands.Limits.Count==13 && commands.Limits.All(x=>x==17),"every source keyset query actually bounded to requested chunk size");
        Check(authority.Rows.Count==205,"all pre-eventlog own masters across tenant companies exported");
        Check(store.Queries.All(x=>x==typeof(Account)||x==typeof(AccountType)||x==typeof(AccountGroup)),"authoritative wave never queries foreign projections");
        var definitions=authority.Rows.Select(x=>(AccountReferenceChangedV1)x.Fact).ToArray();
        Check(definitions.All(x=>x.TenantId==tenant) && definitions.Select(x=>x.CompanyId).Distinct().Count()==2,"all companies and no foreign tenant masters");
        Check(authority.Rows.All(x=>x.Fact.EventId==Guid.Empty && x.Version==((AccountReferenceChangedV1)x.Fact).Version) && authority.Rows.Select(x=>x.Key).Distinct().Count()==205,"stable company/source IDs and exact owner source versions, root assigns event IDs");
        Check(definitions.Any(x=>x.Version>int.MaxValue),"Chart source long versions never narrowed");
        foreach(var fact in definitions)
        {
            var account=await db.Set<Account>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x=>x.Id==fact.Id);
            var type=await db.Set<AccountType>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x=>x.Id==account.AccountTypeId);
            var group=account.AccountGroupId.HasValue?await db.Set<AccountGroup>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x=>x.Id==account.AccountGroupId):null;
            if(fact.Timestamp.UtcDateTime!=(account.DeletedAt??account.ModifiedAt??account.CreatedAt)||fact.Timestamp.Offset!=TimeSpan.Zero||fact.Version!=account.Version||fact.AccountTypeId!=account.AccountTypeId||fact.AccountGroupId!=account.AccountGroupId||fact.CurrencyId!=account.CurrencyId||fact.Code!=account.AccountNumber||fact.Name!=account.Name||fact.IsPostingAllowed!=account.IsPostingAllowed||fact.IsControlAccount!=account.IsControlAccount||fact.RequiresCostCenter!=account.RequiresCostCenter||fact.RequiresProfitCenter!=account.RequiresProfitCenter||fact.IsActive!=(account.IsActive&&!account.IsDeleted&&type.IsActive&&!type.IsDeleted&&(group is null||group.IsActive&&!group.IsDeleted))||fact.OpenedDate!=DateOnly.FromDateTime(date)||fact.ClosedDate!=DateOnly.FromDateTime(date.AddYears(1))||!fact.AllowedRoles.SequenceEqual(new[]{"InventoryAsset"}))throw new Exception("Incorrect authoritative Chart fact");
        }
        Check(true,"every exact master pin/roles/flags/UTC audit/effectivity/tombstone matches own authority");
        var repaged=new Capture();await source.ExportAsync(request with{ChunkSize=100},repaged,default);
        Check(authority.Rows.Select(x=>(x.Key,x.Version,JsonSerializer.Serialize(x.Fact,x.Fact.GetType()))).SequenceEqual(repaged.Rows.Select(x=>(x.Key,x.Version,JsonSerializer.Serialize(x.Fact,x.Fact.GetType())))),"keyset source payload/order independent of chunk size");
        context.Current=Scope();var reconciled=new Capture();await derived.ExportAsync(request,reconciled,default);
        foreach(var row in reconciled.Rows)
        {
            var fact=(AccountReferenceChangedV1)row.Fact;var definition=definitions.Single(x=>x.Id==fact.Id);
            var ready=!fact.CurrencyId.HasValue||fact.CurrencyId==currencies[0];
            if(JsonSerializer.Serialize(fact with{IsActive=definition.IsActive})!=JsonSerializer.Serialize(definition)||fact.IsActive!=(definition.IsActive&&ready))throw new Exception("Derived mutated definition or used old/wrong-scope currency");
        }
        Check(reconciled.Rows.Count==205,"derived wave exports every own master without mutating source version");
        Check(reconciled.Rows.Any(x=>((AccountReferenceChangedV1)x.Fact).CurrencyId==currencies[0]&&((AccountReferenceChangedV1)x.Fact).IsActive),"derived ready uses new active currency despite corrupt inactive old epoch");
        Check(reconciled.Rows.Where(x=>((AccountReferenceChangedV1)x.Fact).CurrencyId==currencies[1]).All(x=>!((AccountReferenceChangedV1)x.Fact).IsActive),"derived inactive uses new retired currency despite active old epoch");
        Check(reconciled.Rows.Where(x=>((AccountReferenceChangedV1)x.Fact).CurrencyId==currencies[2]).All(x=>!((AccountReferenceChangedV1)x.Fact).IsActive),"wrong-company currency cannot fill missing global new-epoch evidence");
        Check(before==await Snapshot()&&store.Writes==0&&!db.ChangeTracker.HasChanges(),"both export waves leave master versions/audit/history/projections/outbox unchanged");
        foreach(var invalid in new[]{request with{ChunkSize=0},request with{ChunkSize=101},request with{Owner="Finance.Foreign"},request with{TenantId=Guid.Empty},request with{GenerationId=Guid.Empty},request with{ClaimNumber=0}})
            await Reject(()=>source.ExportAsync(invalid,new Capture(),default),"invalid authoritative request rejected");
        foreach(var invalid in new ProjectionExecutionScope?[]{null,Scope() with{Kind=ProjectionExecutionKind.CurrentEvent},Scope() with{Kind=ProjectionExecutionKind.FrozenExport},Scope() with{GenerationId=Guid.NewGuid()},Scope() with{Owner="Finance.Foreign"},Scope() with{TenantId=otherTenant},Scope() with{OperationId=Guid.NewGuid()},Scope() with{ClaimNumber=5},Scope() with{AllCompanies=false}})
        {context.Current=invalid;await Reject(()=>derived.ExportAsync(request,new Capture(),default),"untrusted derived scope rejected");}
        context.Current=Scope();await Reject(()=>new ChartCurrencyReferenceHandler(store,context).HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=tenant,Id=currencies[0],Version=10,Kind="Currency",Code="TEST",Name="Test",IsActive=true}),"derived read-only scope rejects handler before any write");
        using(var cancellation=new CancellationTokenSource())
        {cancellation.Cancel();var capture=new Capture();try{await source.ExportAsync(request,capture,cancellation.Token);throw new Exception("Cancellation missing");}catch(OperationCanceledException){Check(capture.Rows.Count==0,"cancelled source export emits no facts");}}
        using(var cancellation=new CancellationTokenSource())
        {var capture=new Capture(()=>cancellation.Cancel());try{await derived.ExportAsync(request,capture,cancellation.Token);throw new Exception("Midpage cancellation missing");}catch(OperationCanceledException){Check(capture.Rows.Count==1,"derived cancellation checked before each fact");}}
        var target=await db.Set<Account>().IgnoreQueryFilters().AsNoTracking().FirstAsync(x=>x.TenantId==tenant);var originalVersion=target.Version;
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,0L));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"zero own source version fails FrozenSourceUnknown");
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,originalVersion).SetProperty(x=>x.AccountTypeId,Guid.NewGuid()));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"missing canonical own type pin fails FrozenSourceUnknown");
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.AccountTypeId,target.AccountTypeId).SetProperty(x=>x.AllowedRolesJson,"not-json"));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"malformed canonical posting roles fail FrozenSourceUnknown");
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.AllowedRolesJson,target.AllowedRolesJson).SetProperty(x=>x.AccountGroupId,(Guid?)Guid.NewGuid()));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"missing company-local canonical group pin fails FrozenSourceUnknown");
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.AccountGroupId,target.AccountGroupId).SetProperty(x=>x.ClosedDate,target.OpenedDate));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"invalid canonical effectivity fails FrozenSourceUnknown");
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.ClosedDate,target.ClosedDate));
        await db.Set<AccountType>().Where(x=>x.Id==activeType.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,0L));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"unknown own type source version fails FrozenSourceUnknown");
        await db.Set<AccountType>().Where(x=>x.Id==activeType.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,activeType.Version));
        await db.Set<ChartCurrencyReference>().Where(x=>x.Id==currencies[0]&&x.GenerationId==generation).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,0L));
        await Reject(()=>derived.ExportAsync(request,new Capture(),default),"new-epoch currency with unknown source version fails FrozenSourceUnknown");
        await db.Set<ChartCurrencyReference>().Where(x=>x.Id==currencies[0]&&x.GenerationId==generation).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.Version,9L));
        await db.Set<Account>().IgnoreQueryFilters().Where(x=>x.Id==target.Id).ExecuteUpdateAsync(x=>x.SetProperty(x=>x.CreatedAt,default(DateTime)).SetProperty(x=>x.ModifiedAt,(DateTime?)null).SetProperty(x=>x.DeletedAt,(DateTime?)null));
        await Reject(()=>source.ExportAsync(request,new Capture(),default),"missing own UTC source audit fails FrozenSourceUnknown");
        Check(store.Writes==0,"all source and scope rejections remain read-only");
        Console.WriteLine($"Frozen Chart verification: {assertions} assertions passed; disposable SQLite only.");return assertions;
    }
    private sealed class Capture(Action? afterWrite=null):IFrozenReferenceWriter
    {
        public List<(IIntegrationEvent Fact,string Key,long Version)> Rows{get;}=[];
        public Task WriteAsync(IIntegrationEvent fact,string key,long version,CancellationToken ct){ct.ThrowIfCancellationRequested();Rows.Add((fact,key,version));afterWrite?.Invoke();return Task.CompletedTask;}
    }
    private sealed class SourceCommands:DbCommandInterceptor
    {
        public List<int> Limits{get;}=[];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {
            if(command.CommandText.Contains("FROM \"Account\"") && command.CommandText.Contains("LIMIT"))
            {
                var tail=command.CommandText[(command.CommandText.LastIndexOf("LIMIT",StringComparison.Ordinal)+5)..].Trim().TrimEnd(';');
                var parameter=command.Parameters.Cast<DbParameter>().SingleOrDefault(x=>x.ParameterName==tail);
                Limits.Add(parameter is null?int.Parse(tail):Convert.ToInt32(parameter.Value));
            }
            return ValueTask.FromResult(result);
        }
    }
    private sealed class FrozenStore(OwnerDb db):IModuleStore<FinanceChartOfAccountsModule>
    {
        public int Writes{get;private set;}public List<Type> Queries{get;}=[];
        public IQueryable<T> Query<T>()where T:class{Queries.Add(typeof(T));return db.Set<T>();}
        public void Add<T>(T row)where T:class{Writes++;throw new Exception("Read only");}public void Remove<T>(T row)where T:class{Writes++;throw new Exception("Read only");}
        public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;throw new Exception("Read only");}
        public Task SaveChangesAsync(CancellationToken ct=default){Writes++;throw new Exception("Read only");}public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){Writes++;throw new Exception("Read only");}
    }
}
