using System.Reflection;
using Xunit;
using OberstoneERP.Tests.FinalizationVerification;
var passed=0;var failed=0;
foreach(var method in typeof(ProjectionRebuildFinalizationTests).GetMethods().Where(x=>x.GetCustomAttribute<FactAttribute>() is not null).OrderBy(x=>x.Name,StringComparer.Ordinal))
{
 try{var result=method.Invoke(new ProjectionRebuildFinalizationTests(),null);if(result is Task task)await task;Console.WriteLine("PASS "+method.Name);passed++;}
 catch(Exception e){if(e is TargetInvocationException {InnerException:not null} wrapper)e=wrapper.InnerException!;Console.WriteLine("FAIL "+method.Name+" "+e);failed++;}
}
Console.WriteLine($"Finalization finite tests: {passed} PASS, {failed} FAIL; genuine abort positives + final negatives, no full final release/operator completion proof.");return failed==0?0:1;