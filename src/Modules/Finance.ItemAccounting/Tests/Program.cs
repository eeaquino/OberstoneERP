using System.Reflection;
using Xunit;
var passed=0;var failed=0;
foreach(var type in Assembly.GetExecutingAssembly().GetTypes().Where(x=>x.IsPublic && !x.IsAbstract))
foreach(var method in type.GetMethods().Where(x=>x.GetCustomAttribute<FactAttribute>() is not null))
{
 try {var result=method.Invoke(Activator.CreateInstance(type),null);if(result is Task task)await task;Console.WriteLine($"PASS {type.Name}.{method.Name}");passed++;}
 catch(Exception exception){var error=exception is TargetInvocationException {InnerException:not null} invocation?invocation.InnerException:exception;Console.WriteLine($"FAIL {type.Name}.{method.Name}: {error}");failed++;}
}
Console.WriteLine($"Finance owner tests: {passed} passed, {failed} failed.");return failed==0?0:1;
