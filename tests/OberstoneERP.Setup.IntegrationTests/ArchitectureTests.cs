using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Checks compiled assembly boundaries without starting the host or opening any database.</summary>
public sealed class ArchitectureTests
{
    private static readonly string[] ModulePrefixes =
        ["Finance.", "Inventory.", "Manufacturing.", "HR.", "Sales.", "Purchasing.", "Quality.", "Platform."];

    public static IEnumerable<object[]> Owners => SetupComposition.Owners.Select(owner => new object[] { owner });

    [Theory]
    [MemberData(nameof(Owners))]
    public void ImplementedOwnerDoesNotReferenceForeignImplementationOrHost(string owner)
    {
        var assembly = Assembly.Load(owner);
        var forbidden = assembly.GetReferencedAssemblies().Select(reference => reference.Name!)
            .Where(name => name == "OberstoneERP" ||
                (IsModule(name) && !name.EndsWith(".Contracts", StringComparison.Ordinal) &&
                 name != owner && name != "Finance.Common"))
            .ToArray();
        Assert.True(forbidden.Length == 0, $"{owner} references foreign implementations: {string.Join(", ", forbidden)}");
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
            reference.Name is "Anoi.ModuleMessenger.EntityFrameworkCore" or "Anoi.ModuleMessenger.DependencyInjection");
    }

    [Theory]
    [MemberData(nameof(Owners))]
    public void PublisherContractsDoNotReferenceHostOrModuleImplementations(string owner)
    {
        var assembly = Assembly.Load(owner + ".Contracts");
        var forbidden = assembly.GetReferencedAssemblies().Select(reference => reference.Name!)
            .Where(name => name == "OberstoneERP" || name == "OberstoneERP.Setup" ||
                (IsModule(name) && !name.EndsWith(".Contracts", StringComparison.Ordinal)) ||
                name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
                name is "Anoi.ModuleMessenger.EntityFrameworkCore" or "Anoi.ModuleMessenger.DependencyInjection")
            .ToArray();
        Assert.True(forbidden.Length == 0, $"{assembly.GetName().Name} must be infrastructure independent: {string.Join(", ", forbidden)}");
    }

    [Theory]
    [MemberData(nameof(Owners))]
    public void SetupEndpointsNeverInjectDbContext(string owner)
    {
        var endpoints = Assembly.Load(owner).GetTypes().Where(type => !type.IsAbstract && IsEndpoint(type)).ToArray();
        Assert.NotEmpty(endpoints);
        foreach (var endpoint in endpoints)
        {
            var injected = endpoint.GetConstructors().SelectMany(constructor => constructor.GetParameters())
                .Where(parameter => typeof(DbContext).IsAssignableFrom(parameter.ParameterType)).ToArray();
            Assert.True(injected.Length == 0, $"{endpoint.FullName} injects a DbContext instead of its IModuleStore boundary.");
        }
    }

    [Fact]
    public void SharedSetupDependsOnMessagingContractsNotHostOrMessagingInfrastructure()
    {
        var references = typeof(IRequestScope).Assembly.GetReferencedAssemblies();
        Assert.Contains(references, reference => reference.Name == "Anoi.ModuleMessenger.Contracts");
        Assert.DoesNotContain(references, reference => reference.Name == "OberstoneERP" ||
            (reference.Name is { } name && IsModule(name)) ||
            reference.Name is "Anoi.ModuleMessenger.EntityFrameworkCore" or "Anoi.ModuleMessenger.DependencyInjection");
    }

    private static bool IsModule(string name) => ModulePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
    private static bool IsEndpoint(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
            if (current.Namespace == "FastEndpoints" && current.Name.StartsWith("Endpoint", StringComparison.Ordinal)) return true;
        return false;
    }
}
