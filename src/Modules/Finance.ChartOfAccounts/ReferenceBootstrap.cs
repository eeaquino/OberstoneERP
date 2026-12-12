using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
namespace OberstoneERP.Modules.Finance.ChartOfAccounts;
public sealed class BootstrapRequest {public int Page{get;set;}=1;public int PageSize{get;set;}=25;}
public sealed class AccountReferenceBootstrap(IModuleStore<FinanceChartOfAccountsModule> store,ChartSetupService service,IRequestScope scope):Endpoint<BootstrapRequest,object>
{
 public override void Configure(){Post("/api/v1/finance/gl-accounts/reference-bootstrap");}
 public override async Task HandleAsync(BootstrapRequest r,CancellationToken ct)
 {
  Api.RequirePermission(scope,"setup.bootstrap");
  var response=await store.WriteAsync(async token=>
  {
   // Include tombstones and retain source versions. Run reviewed pagination against a snapshot boundary and replay deltas at cutover.
   var fetched=await store.Query<Account>().Where(x=>x.TenantId==scope.TenantId && x.CompanyId==scope.CompanyId).OrderBy(x=>x.Id).Skip(Api.PageOffset(r.Page,r.PageSize)).Take(Api.PageSize(r.PageSize)+1).ToListAsync(token);
   foreach(var account in fetched.Take(Api.PageSize(r.PageSize)))await service.PublishAccountAsync(account,token);
   await store.SaveChangesAsync(token);return Api.Page(fetched.Select(x=>new{x.Id,x.Version}).ToArray(),r.Page,r.PageSize);
  },ct);await Send.OkAsync(response,ct);
 }
}
