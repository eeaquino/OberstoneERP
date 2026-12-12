using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Costing;

// Actual owner SQLite model plus the genuine shared-root DateTimeOffset binary storage representation.
sealed class CanonicalCostingPrecisionDb(DbContextOptions<CanonicalCostingPrecisionDb> options):DbContext(options)
{
 protected override void OnModelCreating(ModelBuilder model)
 {
  model.AddInventoryCostingSetupEntities();var converter=new DateTimeOffsetToBinaryConverter();
  foreach(var type in new[]{typeof(CostingPartReference),typeof(CostingCatalogReference),typeof(CostingRateReference),typeof(ReleasedCostInput)})model.Entity(type).Property("SourceTimestamp").HasConversion(converter);
  model.Entity<ReleasedCostInput>().Property(x=>x.ReleaseTimestamp).HasConversion(converter);model.Entity<ReleasedCostInput>().Property(x=>x.EligibilityTimestamp).HasConversion(converter);
 }
}
sealed class CanonicalCostingPrecisionStore(CanonicalCostingPrecisionDb db):IModuleStore<InventoryCostingModule>
{
 public IQueryable<T> Query<T>()where T:class
 {
  if(typeof(T)!=typeof(CostingPartReference)&&typeof(T)!=typeof(CostingCatalogReference)&&typeof(T)!=typeof(CostingRateReference)&&typeof(T)!=typeof(ReleasedCostInput))throw new Exception("Canonical precision reader accessed a non-projection table.");return db.Set<T>();
 }
 public void Add<T>(T entity)where T:class=>throw new Exception("Canonical reader writes");public void Remove<T>(T entity)where T:class=>throw new Exception("Canonical reader writes");public Task<T> WriteAsync<T>(Func<CancellationToken,Task<T>> action,CancellationToken ct=default)=>throw new Exception("Canonical reader writes");public Task SaveChangesAsync(CancellationToken ct=default)=>throw new Exception("Canonical reader saves");public Task PublishAsync(IIntegrationEvent message,CancellationToken ct=default)=>throw new Exception("Canonical reader publishes");
}
