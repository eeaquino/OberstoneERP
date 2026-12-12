using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Infrastructure.Setup;

// TEST-ONLY access to ACTUAL internal ROOT mint when compiling the new coordinator outside ROOT.
// No fake lease/admission, no bool capability, no effect callback substitute.
internal static class ActualRootMintTestAccess
{
 public static Task<ProjectionRebuildWorkerLease> MintAsync(this ProjectionRebuildWorkerLeaseGuard guard,DbContext db,Guid op,Guid worker,long claim,CancellationToken ct=default)
  =>(Task<ProjectionRebuildWorkerLease>)typeof(ProjectionRebuildWorkerLeaseGuard).GetMethod("MintAsync",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(guard,[db,op,worker,claim,ct])!;
}
