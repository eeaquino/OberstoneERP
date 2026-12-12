using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Modules.Finance.ChartOfAccounts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Controlling;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Setup;

SQLitePCL.Batteries_V2.Init();
await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
await using var db = new OwnerDb(new DbContextOptionsBuilder<OwnerDb>().UseSqlite(connection).Options); await db.Database.EnsureCreatedAsync();
var tenant=Guid.NewGuid(); var company=Guid.NewGuid(); var otherCompany=Guid.NewGuid(); var currencyId=Guid.NewGuid(); var siteId=Guid.NewGuid(); var shadow=Guid.NewGuid();
var context=new Execution(); var chart=new Store<FinanceChartOfAccountsModule>(db); var controlling=new Store<FinanceControllingModule>(db);
var chartCurrency=new ChartCurrencyReferenceHandler(chart,context); var chartScope=new ChartScopeReferenceHandler(chart,context);
var controlCurrency=new ControllingCurrencyReferenceHandler(controlling,context); var controlScope=new ControllingScopeReferenceHandler(controlling,context);
int assertions=0;
void Check(bool value,string label){if(!value)throw new Exception(label);assertions++;Console.WriteLine("PASS "+label);}
async Task Reject(Func<Task> action,string label){try{await action();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
void Enter(string owner,Guid generation,ProjectionExecutionKind kind,Guid? target=null)=>context.Current=new(owner,tenant,target??company,generation,kind,Guid.NewGuid(),1);
var currency=new BootstrapReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=Guid.Empty,Id=currencyId,Version=5,Kind="Currency",Code="USD",Name="Dollar",IsActive=true};
var site=new ScopeReferenceChangedV1{EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=siteId,Version=5,Kind="Site",Code="SITE",Name="Site",IsActive=true};
// No foreign masters are present in this relational model; these handlers may only read local evidence.
Check(db.Model.GetEntityTypes().All(x=>x.ClrType.Assembly==typeof(FinanceChartOfAccountsModule).Assembly || x.ClrType.Assembly==typeof(FinanceControllingModule).Assembly || x.ClrType==typeof(Outbox)),"no foreign-owner master model");
foreach(var type in new[]{typeof(ChartCurrencyReference),typeof(ChartScopeReference),typeof(ChartHandlerReceipt),typeof(ControllingReference),typeof(ControllingReceipt)})
{
 var entity=db.Model.FindEntityType(type)!;
 Check(entity.FindPrimaryKey()!.Properties.Select(x=>x.Name).SequenceEqual(new[]{"TenantId","CompanyId","GenerationId","Id"}),type.Name+" actual composite PK");
 Check(entity.GetIndexes().Where(x=>x.IsUnique).All(x=>new[]{"TenantId","CompanyId","GenerationId"}.All(p=>x.Properties.Any(x=>x.Name==p))),type.Name+" all unique indexes generation qualified");
}
Check(new ChartCurrencyReference().GenerationId==ProjectionGenerations.Legacy && ProjectionGenerations.Legacy!=Guid.Empty,"fixed nonempty legacy CLR default");
Check(db.Model.FindEntityType(typeof(Account))!.FindPrimaryKey()!.Properties.Single().Name=="Id" && db.Model.FindEntityType(typeof(CostCenter))!.FindPrimaryKey()!.Properties.Single().Name=="Id","business PKs unchanged");
var services=new ServiceCollection().AddChartOfAccountsSetup().AddControllingSetup();
var registry=new ProjectionHandlerRegistry(services.Where(x=>x.ServiceType==typeof(ProjectionHandlerRegistration)).Select(x=>(ProjectionHandlerRegistration)x.ImplementationInstance!));
foreach(var pair in new[]{(typeof(ChartCurrencyReferenceHandler),typeof(BootstrapReferenceChangedV1),"Finance.ChartOfAccounts"),(typeof(ChartScopeReferenceHandler),typeof(ScopeReferenceChangedV1),"Finance.ChartOfAccounts"),(typeof(ControllingCurrencyReferenceHandler),typeof(BootstrapReferenceChangedV1),"Finance.Controlling"),(typeof(ControllingScopeReferenceHandler),typeof(ScopeReferenceChangedV1),"Finance.Controlling")})
 Check(registry.Find(pair.Item1,pair.Item2) is {Role:RebuildHandlerRole.Projection} r && r.Owner==pair.Item3,"actual role "+pair.Item1.Name);
Check(registry.Find(typeof(DimensionService),typeof(ScopeReferenceChangedV1)) is null,"business service never tagged projection");
await chartCurrency.HandleAsync(currency); await controlCurrency.HandleAsync(currency); await chartScope.HandleAsync(site); await controlScope.HandleAsync(site);
var account=new Account{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CurrencyId=currencyId,AccountNumber="100",Name="Cash",Version=20,CreatedAt=DateTime.UtcNow,IsActive=true,AccountTypeId=Guid.NewGuid()};
var order=new InternalOrder{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,CurrencyId=currencyId,OrderNumber="ORDER",Name="Order",Version=30,CreatedAt=DateTime.UtcNow};
var cost=new CostCenter{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=company,SiteId=siteId,Code="COST",Name="Cost",Version=40,CreatedAt=DateTime.UtcNow};
var otherCost=new CostCenter{Id=Guid.NewGuid(),TenantId=tenant,CompanyId=otherCompany,SiteId=siteId,Code="OTHER-COST",Name="Other cost",Version=50,CreatedAt=DateTime.UtcNow};
db.AddRange(account,order,cost,otherCost);await db.SaveChangesAsync();
var outbox=await db.Set<Outbox>().CountAsync();
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.StandbyReplay); await chartCurrency.HandleAsync(currency); await chartCurrency.HandleAsync(currency); await chartScope.HandleAsync(site);
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay); await controlCurrency.HandleAsync(currency); await controlCurrency.HandleAsync(currency); await controlScope.HandleAsync(site); await controlScope.HandleAsync(site);
Check(account.Version==20 && order.Version==30 && cost.Version==40 && account.ModifiedAt is null && order.ModifiedAt is null && cost.ModifiedAt is null,"shadow leaves own business versions and audit unchanged");
Check(await db.Set<Outbox>().CountAsync()==outbox && chart.Published==0 && controlling.Published==0,"shadow emits no outgoing events/outbox");
Check(await db.Set<ChartCurrencyReference>().CountAsync(x=>x.Id==currencyId)==2 && await db.Set<ControllingReference>().CountAsync(x=>x.Id==currencyId)==2,"global Company0 same source coexists old/new epoch");
Check(await db.Set<ChartHandlerReceipt>().CountAsync(x=>x.EventId==currency.EventId)==2 && await db.Set<ControllingReceipt>().CountAsync(x=>x.EventId==currency.EventId)==2,"same fact applied exactly once per generation receipts");
var otherSite=site with{CompanyId=otherCompany};
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.StandbyReplay,otherCompany);await chartScope.HandleAsync(otherSite);
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay,otherCompany);await controlScope.HandleAsync(otherSite);
Check(await db.Set<ChartScopeReference>().CountAsync(x=>x.Id==siteId)==3 && await db.Set<ControllingReference>().CountAsync(x=>x.Id==siteId)==3,"same source ID coexists across generations and companies");
Check(await db.Set<ControllingReceipt>().CountAsync(x=>x.EventId==site.EventId)==3,"same event receipt scoped to company and generation");
var retired=currency with{EventId=Guid.NewGuid(),Version=6,IsActive=false,IsDeleted=true};
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.StandbyReplay);await chartCurrency.HandleAsync(retired);await chartCurrency.HandleAsync(currency with{EventId=Guid.NewGuid()});await chartCurrency.HandleAsync(currency with{EventId=Guid.NewGuid(),Version=6});
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay);await controlCurrency.HandleAsync(retired);await controlCurrency.HandleAsync(currency with{EventId=Guid.NewGuid()});await controlCurrency.HandleAsync(currency with{EventId=Guid.NewGuid(),Version=6});
Check(!(await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.GenerationId==shadow)).IsActive && (await db.Set<ControllingReference>().SingleAsync(x=>x.GenerationId==shadow && x.Kind=="Currency")).IsDeleted,"strict stale and equal-version tombstone guards retained");
Check((await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.GenerationId==ProjectionGenerations.Legacy)).Version==5 && (await db.Set<ControllingReference>().SingleAsync(x=>x.GenerationId==ProjectionGenerations.Legacy && x.Kind=="Currency")).Version==5,"shadow does not touch old current evidence");
var requestScope=new RequestScope(tenant,company);
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.StandbyReplay);
Check(!await new ChartSetupService(chart,requestScope,context).CurrencyReadyAsync(currencyId,default),"chart readiness uses new epoch, not old active currency");
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay);
Check((await new DimensionService(controlling,requestScope,context).ReferenceAsync("Currency",currencyId,default)).Status=="Inactive","controlling readiness uses new epoch, not old active currency");
context.Current=null;
Check(await new ChartSetupService(new Store<FinanceChartOfAccountsModule>(db){PublishedGeneration=ProjectionGenerations.Legacy},requestScope).CurrencyReadyAsync(currencyId,default) && (await new DimensionService(new Store<FinanceControllingModule>(db){PublishedGeneration=ProjectionGenerations.Legacy},requestScope).ReferenceAsync("Currency",currencyId,default)).Status=="Ready","legacy live readiness ignores standby tombstones");
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.FrozenExport);var chartWrites=chart.Writes;await Reject(()=>chartCurrency.HandleAsync(retired),"frozen chart currency rejected");await Reject(()=>chartScope.HandleAsync(site),"frozen chart scope rejected");Check(chart.Writes==chartWrites,"frozen chart never starts write transaction");
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.FrozenExport);var controlWrites=controlling.Writes;await Reject(()=>controlCurrency.HandleAsync(retired),"frozen controlling currency rejected");await Reject(()=>controlScope.HandleAsync(site),"frozen controlling scope rejected");Check(controlling.Writes==controlWrites,"frozen controlling never starts write transaction");
Enter("Finance.ChartOfAccounts",Guid.Empty,ProjectionExecutionKind.StandbyReplay);await Reject(()=>chartCurrency.HandleAsync(retired),"empty trusted generation rejected");
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay);await Reject(()=>chartCurrency.HandleAsync(retired),"cross-owner execution rejected");
context.Current=null;
await chartCurrency.HandleAsync(retired);await controlCurrency.HandleAsync(retired);
Check(account.Version==21 && order.Version==31,"normal live preserves business invalidation behavior");
Check(await db.Set<Outbox>().CountAsync()==outbox+2 && chart.Published==1 && controlling.Published==1,"normal live preserves account/order publications");
var liveSite=site with{EventId=Guid.NewGuid(),Version=6,IsActive=false,IsDeleted=true};await controlScope.HandleAsync(liveSite);
Check(cost.Version==41 && controlling.Published==2,"normal live scope invalidation still changes and publishes cost center");
Check(otherCost.Version==50 && otherCost.ModifiedAt is null,"same site source ID in other company cannot mutate its business masters");
var before=await db.Set<Outbox>().CountAsync();await chartCurrency.HandleAsync(retired);await controlCurrency.HandleAsync(retired);await controlScope.HandleAsync(liveSite);
Check(await db.Set<Outbox>().CountAsync()==before && account.Version==21 && order.Version==31 && cost.Version==41,"live duplicate receipts prevent repeated side effects");
Check(!typeof(ProjectionEntity).IsAssignableFrom(typeof(Account)) && !typeof(ProjectionEntity).IsAssignableFrom(typeof(InternalOrder)),"masters remain business entities");
var next=currency with{EventId=Guid.NewGuid(),Version=7};
Enter("Finance.ChartOfAccounts",shadow,ProjectionExecutionKind.CurrentEvent);await chartCurrency.HandleAsync(next);
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.CurrentEvent);await controlCurrency.HandleAsync(next);
Check(account.Version==22 && order.Version==32 && chart.Published==2 && controlling.Published==3,"trusted current epoch is live, not blanket replay suppression");
Check((await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.GenerationId==shadow)).Version==7 && (await db.Set<ChartCurrencyReference>().SingleAsync(x=>x.GenerationId==ProjectionGenerations.Legacy)).Version==6,"current nonlegacy epoch targets only its generation");
// Simulate infrastructure's automatic published-epoch mask with NO ambient handler execution scope.
Enter("Finance.Controlling",shadow,ProjectionExecutionKind.StandbyReplay);
await controlScope.HandleAsync(new(){EventId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,Id=company,Version=1,Kind="Company",Code="CO",Name="Company",IsActive=true});
context.Current=null;
var publishedChart=new Store<FinanceChartOfAccountsModule>(db){PublishedGeneration=shadow};
var publishedControl=new Store<FinanceControllingModule>(db){PublishedGeneration=shadow};
var liveChartService=new ChartSetupService(publishedChart,requestScope,context);
var liveControlService=new DimensionService(publishedControl,requestScope,context);
Check(await liveChartService.CurrencyReadyAsync(currencyId,default),"null ambient scope chart read inherits published nonlegacy generation");
Check(await liveChartService.SiteReadyAsync(siteId,default),"null ambient scope chart site inherits published nonlegacy generation");
Check((await liveControlService.ReferenceAsync("Currency",currencyId,default)).Status=="Ready","null ambient scope controlling read inherits published nonlegacy generation");
await publishedControl.WriteAsync(async ct=>{await liveControlService.PublishAsync("InternalOrder",new(){Id=order.Id,Version=order.Version,Code=order.OrderNumber,Name=order.Name,CurrencyId=currencyId,IsActive=true,AllowPosting=true},ct);return true;});
Check(publishedControl.LastPublished is OberstoneERP.Modules.Finance.Controlling.Contracts.DimensionReferenceChangedV1{IsActive:true},"null ambient scope live dimension publisher uses published nonlegacy eligibility");
Console.WriteLine($"Owner generation verification: {assertions} assertions passed; disposable SQLite only.");
var exportAssertions=await FrozenExportChecks.Run();
var importAssertions=await SealedChartImportChecks.Run();
var canonicalAssertions=await CanonicalChartChecks.Run();
Console.WriteLine($"Chart owner combined verification: {assertions+exportAssertions+importAssertions+canonicalAssertions} assertions passed.");

sealed class RequestScope(Guid tenant,Guid company):IRequestScope
{
 public Guid TenantId=>tenant;public Guid CompanyId=>company;public Guid UserId=>Guid.Empty;public bool HasPermission(string permission)=>true;
}
sealed class Execution:IProjectionExecutionContext {public ProjectionExecutionScope? Current{get;set;}}
sealed class Outbox {public int Id{get;set;}public Guid EventId{get;set;}}
sealed class OwnerDb(DbContextOptions<OwnerDb> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder m)
 {
  m.AddControllingSetupEntities();m.AddChartOfAccountsSetupEntities();
  // Chart business classes carry legacy foreign navigation properties: isolate the owner test model explicitly.
  foreach(var type in new[]{typeof(Account),typeof(AccountType),typeof(AccountGroup)})
  {
   var b=m.Entity(type);foreach(var property in type.GetProperties().Where(x=>!x.PropertyType.IsValueType && x.PropertyType!=typeof(string)))b.Ignore(property.Name);
   b.HasKey("Id");
  }
  m.Entity<Account>().HasIndex(x=>new{x.CompanyId,x.AccountNumber}).IsUnique();m.Entity<AccountType>().HasIndex(x=>new{x.TenantId,x.Code}).IsUnique();m.Entity<AccountGroup>().HasIndex(x=>new{x.CompanyId,x.Code}).IsUnique();
  m.Entity<Account>().HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<Outbox>().HasKey(x=>x.Id);
 }
}
sealed class Store<TModule>(OwnerDb db):IModuleStore<TModule> where TModule:class
{
 public int Writes{get;private set;}public int Published{get;private set;}public Guid? PublishedGeneration{get;init;}public IIntegrationEvent? LastPublished{get;private set;}
 public IQueryable<T> Query<T>() where T:class
 {
  var query=db.Set<T>().AsQueryable();
  return PublishedGeneration.HasValue && typeof(ProjectionEntity).IsAssignableFrom(typeof(T)) ? query.Where(x=>EF.Property<Guid>(x,"GenerationId")==PublishedGeneration.Value) : query;
 }public void Add<T>(T row) where T:class=>db.Add(row);public void Remove<T>(T row) where T:class=>db.Remove(row);
 public async Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)
 {
  Writes++;await using var tx=await db.Database.BeginTransactionAsync(ct);
  try{var result=await action(ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}catch{await tx.RollbackAsync(ct);db.ChangeTracker.Clear();throw;}
 }
 public Task SaveChangesAsync(CancellationToken ct=default)=>db.SaveChangesAsync(ct);
 public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){Published++;LastPublished=fact;db.Add(new Outbox{EventId=fact.EventId});return db.SaveChangesAsync(ct);}
}
