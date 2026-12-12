using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
namespace OberstoneERP.Modules.Finance.ItemAccounting;
public sealed class CurrencyProjection : ProjectionEntity {public string Code{get;set;}="";public DateTimeOffset ObservedAt{get;set;}}
public sealed class CurrencyReferenceHandler(IModuleStore<FinanceItemAccountingModule> store,AccountingService service,IProjectionExecutionContext? execution=null):IIntegrationEventHandler<BootstrapReferenceChangedV1>
{
 public Task HandleAsync(BootstrapReferenceChangedV1 m,CancellationToken ct=default)
 {
  if(m.Kind!="Currency")return Task.CompletedTask;
  if(execution?.Current?.ReadOnly==true)throw new InvalidOperationException("Projection export scopes are read-only.");
  var generation=execution?.Current?.GenerationId;
  return store.WriteAsync(async token=>
  {
   if(m.EventId==Guid.Empty || m.TenantId==Guid.Empty || m.CompanyId!=Guid.Empty || m.Id==Guid.Empty || m.Version<=0)throw new InvalidOperationException("Invalid currency reference envelope.");
   const string handler=nameof(CurrencyReferenceHandler);var receipt=await store.Query<HandlerReceipt>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==Guid.Empty && (!generation.HasValue || x.GenerationId==generation.Value) && x.Handler==handler && x.EventId==m.EventId,token);
   if(receipt is not null)return false;
   var row=await store.Query<CurrencyProjection>().SingleOrDefaultAsync(x=>x.TenantId==m.TenantId && x.CompanyId==Guid.Empty && (!generation.HasValue || x.GenerationId==generation.Value) && x.Id==m.Id,token);
   if(row is null || row.Version<m.Version || (row.Version==m.Version && ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Finance.ItemAccounting",m)))
   {
    if(row is null){row=new(){Id=m.Id,TenantId=m.TenantId,CompanyId=Guid.Empty,CreatedAt=DateTimeOffset.UtcNow};if(generation.HasValue)row.GenerationId=generation.Value;store.Add(row);}row.Version=m.Version;row.Code=m.Code;row.IsActive=m.IsActive && !m.IsDeleted;row.ObservedAt=DateTimeOffset.UtcNow;row.ModifiedAt=m.Timestamp;await store.SaveChangesAsync(token);
    if(execution?.Current?.IsStandby!=true)
    {
     var companies=await store.Query<PartProjection>().Where(x=>x.TenantId==m.TenantId && (!generation.HasValue || x.GenerationId==generation.Value)).Select(x=>x.CompanyId).Distinct().ToListAsync(token);foreach(var company in companies)await service.InvalidateAsync(m.TenantId,company,token);
    }
   }
   var newReceipt=new HandlerReceipt{Id=Guid.CreateVersion7(),TenantId=m.TenantId,CompanyId=Guid.Empty,EventId=m.EventId,Handler=handler,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow};if(generation.HasValue)newReceipt.GenerationId=generation.Value;store.Add(newReceipt);await store.SaveChangesAsync(token);return true;
  },ct);
 }
}
