using System.Reflection;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Composition-root discovery only; owning modules expose setup registration and contract handlers.</summary>
public static class SetupComposition
{
    public static readonly string[] Owners = ["Finance.Common", "Inventory.Common", "Inventory.Items", "Inventory.Costing",
        "Finance.ChartOfAccounts", "Finance.ItemAccounting", "Finance.Controlling", "Manufacturing.Common", "Manufacturing.BillOfMaterials",
        "Manufacturing.Routing", "Manufacturing.Engineering", "Purchasing.Common"];

    private static Assembly[] Assemblies() => Owners.Select(Assembly.Load).ToArray();
    public static void AddSetupModules(this IServiceCollection services)
    {
        foreach (var assembly in Assemblies())
        {
            foreach (var method in RegistrationMethods(assembly, typeof(IServiceCollection), models: false))
                method.Invoke(null, [services]);
            foreach (var handler in Handlers(assembly)) services.AddScoped(handler);
        }
    }
    public static void AddSetupModuleEntities(this ModelBuilder model)
    {
        foreach (var assembly in Assemblies())
            foreach (var method in RegistrationMethods(assembly, typeof(ModelBuilder), models: true))
                method.Invoke(null, [model]);
    }
    public static void RegisterSetupHandlers(this MessagingConfigBuilder config)
    {
        var register = typeof(MessagingConfigBuilder).GetMethods().Single(m => m.Name == "RegisterHandler" && m.IsGenericMethodDefinition);
        foreach (var assembly in Assemblies())
        {
            foreach (var handler in Handlers(assembly))
            {
                foreach (var contract in handler.GetInterfaces().Where(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)))
                {
                    var wrapped = typeof(ReliableHandler<,>).MakeGenericType(contract.GenericTypeArguments[0], handler);
                    register.MakeGenericMethod(wrapped).Invoke(config, [assembly.GetName().Name!]);
                }
            }
        }
    }
    private static IEnumerable<Type> Handlers(Assembly assembly) => assembly.GetTypes().Where(t =>
        t.IsClass && !t.IsAbstract && !t.ContainsGenericParameters && t.GetInterfaces().Any(i =>
            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)));
    private static IEnumerable<MethodInfo> RegistrationMethods(Assembly assembly, Type argument, bool models) => assembly.GetTypes()
        .Where(t => t.IsAbstract && t.IsSealed).SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
        .Where(m => !m.IsGenericMethod && m.Name.StartsWith("Add", StringComparison.Ordinal) &&
            (models ? m.Name.EndsWith("SetupEntities", StringComparison.Ordinal) : m.Name.EndsWith("Setup", StringComparison.Ordinal)) &&
            m.GetParameters() is [{ ParameterType: var type }] && type == argument);
}
