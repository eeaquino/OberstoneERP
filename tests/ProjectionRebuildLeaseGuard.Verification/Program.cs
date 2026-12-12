using System.Reflection;
using Xunit;
using OberstoneERP.Tests.LeaseGuardVerification;

var passed=0;var failed=0;
foreach(var method in typeof(ProjectionRebuildLeaseGuardTests).GetMethods().Where(x=>x.GetCustomAttribute<FactAttribute>() is not null).OrderBy(x=>x.Name,StringComparer.Ordinal))
{
 try
 {
  var result=method.Invoke(new ProjectionRebuildLeaseGuardTests(),null);
  if(result is Task task)await task;
  Console.WriteLine("PASS "+method.Name);passed++;
 }
 catch(Exception error)
 {
  if(error is TargetInvocationException {InnerException:not null} wrapper)error=wrapper.InnerException!;
  Console.WriteLine("FAIL "+method.Name+" "+error);failed++;
 }
}
Console.WriteLine($"Lease guard primitives: {passed} PASS, {failed} FAIL; no operator/rebuild completion claim.");
return failed==0?0:1;
