using Anoi.ModuleMessenger.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using OberstoneERP.Setup;

internal static class RoutingFrozenOwnAssertions
{
 public static async Task Run()
 {
  await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
  await using var db=new SourceDb(new DbContextOptionsBuilder<SourceDb>().UseSqlite(connection).Options);await db.Database.EnsureCreatedAsync();int count=0;
  void Check(bool value,string label){if(!value)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
  async Task Unknown(Func<Task> action){try{await action();}catch(InvalidOperationException e)when(e.Message.StartsWith("FrozenSourceUnknown:")){Check(true,"Routing invalid canonical source snapshot rejected");return;}throw new Exception("Missing FrozenSourceUnknown rejection");}
  await RoutingChecks.Run(db,Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Check,Unknown);
  Console.WriteLine($"Routing existing source exporter: {count} assertions passed.");
 }
}
public sealed class SourceDb(DbContextOptions<SourceDb> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder model)=>model.AddRoutingSetupEntities();
}
public sealed class ReadStore<TModule>(SourceDb db):IModuleStore<TModule>where TModule:class
{
 public int Mutations{get;private set;}
 public IQueryable<T> Query<T>()where T:class{if(typeof(T)!=typeof(RoutingHeader))throw new Exception("Source queried foreign or reference type");return db.Set<T>();}
 public void Add<T>(T row)where T:class{Mutations++;throw new Exception("Readonly");}public void Remove<T>(T row)where T:class{Mutations++;throw new Exception("Readonly");}
 public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default){Mutations++;throw new Exception("Readonly");}public Task SaveChangesAsync(CancellationToken ct=default){Mutations++;throw new Exception("Readonly");}public Task PublishAsync(IIntegrationEvent fact,CancellationToken ct=default){Mutations++;throw new Exception("Readonly");}
}
public sealed class Sink:IFrozenReferenceWriter
{
 public List<(IIntegrationEvent Fact,string Key,long Version)> Facts{get;}=[];
 public Task WriteAsync(IIntegrationEvent fact,string key,long version,CancellationToken ct){ct.ThrowIfCancellationRequested();Facts.Add((fact,key,version));return Task.CompletedTask;}
}
