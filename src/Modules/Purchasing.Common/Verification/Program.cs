using System.Reflection;
using Purchasing.Verification;
using Xunit;
var count=0;
foreach(var method in typeof(SupplierTests).GetMethods().Where(m=>m.GetCustomAttribute<FactAttribute>()!=null))
{
 var cases=method.GetCustomAttributes<InlineDataAttribute>().Select(x=>x.GetData(method).Single()).ToArray();
 if(cases.Length==0)cases=[[]];
 foreach(var values in cases){try {var value=method.Invoke(new SupplierTests(),values);if(value is Task task)await task;Console.WriteLine("PASS "+method.Name);count++;}catch(Exception e){Console.Error.WriteLine("FAIL "+method.Name+": "+(e.InnerException??e));return 1;}}
}
Console.WriteLine($"Passed {count} owner relational SQLite cases.");return 0;
