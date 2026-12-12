using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OberstoneERP.Modules.Finance.Common;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Setup;
using OberstoneERP.Setup;
using System.Data.Common;

var checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var bounds = new QueryBounds();
await using var db = new Masters(new DbContextOptionsBuilder<Masters>().UseSqlite(connection).AddInterceptors(bounds).Options);
await db.Database.EnsureCreatedAsync();
var tenant = Guid.NewGuid(); var foreign = Guid.NewGuid(); var time = new DateTime(2025,1,2,3,4,5,DateTimeKind.Utc);
db.Add(new Tenant { Id=tenant, Version=17, Code="T", Name="Tenant", IsActive=false, CreatedAt=time, Locale="fr-FR" });
db.Add(new Tenant { Id=foreign, Code="FOREIGN", Name="Hidden" });
var currency = new Currency {Id=Guid.NewGuid(),TenantId=tenant,Version=13,Code="USD",Name="Dollar",Symbol="$",DecimalPlaces=4,IsActive=false,IsDeleted=true,CreatedAt=time,DeletedAt=time.AddDays(1)};
db.Add(currency);
for(var i=0;i<205;i++) db.Add(new Company {Id=Guid.NewGuid(),TenantId=tenant,Version=100+i,Code="C"+i,Name="Company "+i,DefaultCurrencyId=currency.Id,IsActive=i%2==0,IsDeleted=i%3==0,CreatedAt=time});
db.Add(new Company {Id=Guid.NewGuid(),TenantId=foreign,Code="FOREIGN",Name="Hidden"});
var companies= db.ChangeTracker.Entries<Company>().Where(x=>x.Entity.TenantId==tenant).Select(x=>x.Entity).ToArray();
foreach(var c in companies) db.Add(new Site {Id=Guid.NewGuid(),TenantId=tenant,CompanyId=c.Id,Version=9,Code="SITE",Name="Site",IsActive=false,IsDeleted=true,TimeZoneId="UTC",CreatedAt=time});
await db.SaveChangesAsync(); db.ChangeTracker.Clear();
var versions=await db.Set<Company>().OrderBy(x=>x.Id).Select(x=>x.Version).ToArrayAsync();
var store=new Store(db); var exporter=new FinanceCommonFrozenReferenceExporter(store);
var request=new FrozenExportRequest(Guid.NewGuid(),Guid.NewGuid(),tenant,exporter.Owner,Guid.NewGuid(),1);
var writer=new Capture(); bounds.Observe=true;
await exporter.ExportAsync(request,writer,CancellationToken.None); bounds.Observe=false;
Check(writer.Facts.Count==412,"All pre-existing masters beyond first 100 exported, no outbox needed");
Check(writer.Facts.All(x=>x.Fact is BootstrapReferenceChangedV1 b ? b.TenantId==tenant : ((ScopeReferenceChangedV1)x.Fact).TenantId==tenant),"Foreign tenant excluded");
Check(writer.Facts.Select(x=>x.Key).Distinct().Count()==412,"Stable source keys unique across facets");
Check(writer.Facts.All(x=>x.Version>0&&x.Fact.EventId==Guid.Empty),"Positive actual versions, event normalization delegated to root");
Check(writer.Facts.OfType<object>().Count()==412,"Full stream retained");
var tenantFact=(BootstrapReferenceChangedV1)writer.Facts.Single(x=>x.Key.StartsWith("Tenant/")).Fact;
Check(!tenantFact.IsActive &&tenantFact.Locale=="fr-FR"&&tenantFact.Version==17&&tenantFact.Timestamp==new DateTimeOffset(time),"Tenant source-only inactive and actual timestamp");
var currencyFact=(BootstrapReferenceChangedV1)writer.Facts.Single(x=>x.Key.StartsWith("Currency/")).Fact;
Check(currencyFact.CompanyId==Guid.Empty&&currencyFact.IsDeleted&&!currencyFact.IsActive&&currencyFact.DecimalPlaces==4&&currencyFact.Symbol=="$","Global currency/tombstone precision survives");
Check(writer.Facts.Where(x=>x.Key.StartsWith("Company/")).All(x=>((ScopeReferenceChangedV1)x.Fact).CurrencyId==currency.Id),"Default currency pins exact");
Check(writer.Facts.Where(x=>x.Key.StartsWith("Site/")).Select(x=>((ScopeReferenceChangedV1)x.Fact).CompanyId).Distinct().Count()==205,"Across all company sites, not requester company");
var currentVersions=await db.Set<Company>().OrderBy(x=>x.Id).Select(x=>x.Version).ToArrayAsync();
Check(versions.SequenceEqual(currentVersions),"Master versions untouched");
Check(store.Writes==0&&store.Publishes==0,"No business/outbox writes");
Check(exporter.ContractTypes.Count==2&&exporter.ContractTypes.Contains(typeof(ScopeReferenceChangedV1)),"Explicit source contract manifest, no fake handler");
var repeated=new Capture(); await exporter.ExportAsync(request,repeated,CancellationToken.None);
Check(writer.Facts.Select(x=>(x.Key,x.Version,x.Fact.Timestamp)).SequenceEqual(repeated.Facts.Select(x=>(x.Key,x.Version,x.Fact.Timestamp))),"Repeat reads preserve source identity and timestamps");
foreach(var invalid in new[]{request with{Owner="Wrong"},request with{TenantId=Guid.Empty},request with{ExportId=Guid.Empty},request with{ChunkSize=101},request with{ClaimNumber=0}})
{try{await exporter.ExportAsync(invalid,new Capture(),CancellationToken.None);throw new Exception("Invalid request accepted");}catch(ApiException e){Check(e.Status==422,"Invalid trusted request rejected");}}
using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{await exporter.ExportAsync(request,new Capture(),canceled.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){checks++;}}
var legacy = new Currency {Id=Guid.NewGuid(),TenantId=tenant,Version=0,Code="OLD",Name="Unknown source"};db.Add(legacy);await db.SaveChangesAsync();
try{await exporter.ExportAsync(request,new Capture(),CancellationToken.None);throw new Exception("Invented zero version");}catch(InvalidOperationException e){Check(e.Message.Contains("source version"),"Unknown historical versions fail closed");}
Check(bounds.Reads==8,"Primitive GUID keyset pagination executes all eight bounded source pages");
Console.WriteLine($"Finance.Common frozen source export: {checks} checks passed; disposable SQLite only, not whole rebuild proof.");

sealed class Masters(DbContextOptions<Masters> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder m)
 {
  m.Entity<Tenant>().Ignore(x=>x.Companies).Ignore(x=>x.Currencies).Ignore(x=>x.Sites);
  m.Entity<Currency>().Ignore(x=>x.Tenant).Ignore(x=>x.ExchangeRatesFrom).Ignore(x=>x.ExchangeRatesTo).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<Company>().Ignore(x=>x.Tenant).Ignore(x=>x.DefaultCurrency).Ignore(x=>x.Sites).HasQueryFilter(x=>!x.IsDeleted);
  m.Entity<Site>().Ignore(x=>x.Tenant).Ignore(x=>x.Company).HasQueryFilter(x=>!x.IsDeleted);
 }
}
sealed class Store(Masters db):IModuleStore<FinanceCommonModule>
{
 public int Writes,Publishes;
 public IQueryable<T> Query<T>() where T:class=>db.Set<T>();
 public void Add<T>(T row)where T:class{Writes++;throw new Exception("Source exporter wrote");}
 public void Remove<T>(T row)where T:class{Writes++;throw new Exception("Source exporter removed");}
 public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Writes++;throw new Exception("Source exporter transaction owned elsewhere");}
 public Task SaveChangesAsync(CancellationToken ct=default){Writes++;throw new Exception("Source exporter saved");}
 public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default){Publishes++;throw new Exception("Source exporter published");}
}
sealed class Capture:IFrozenReferenceWriter
{
 public List<(IIntegrationEvent Fact,string Key,long Version)> Facts=[];
 public Task WriteAsync(IIntegrationEvent fact,string stableSourceKey,long sourceVersion,CancellationToken ct){ct.ThrowIfCancellationRequested();Facts.Add((fact,stableSourceKey,sourceVersion));return Task.CompletedTask;}
}
sealed class QueryBounds:DbCommandInterceptor
{
 public bool Observe; public int Reads;
 public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
 {
  if(Observe){Reads++;if(!command.CommandText.Contains("LIMIT")||!command.Parameters.Cast<DbParameter>().Any(x=>x.Value is int n&&n is >0 and <=100))throw new Exception("Unbounded frozen page");}
  return ValueTask.FromResult(result);
 }
}
