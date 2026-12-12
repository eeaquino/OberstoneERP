using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Modules.Manufacturing.Routing;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Descriptor normalization only: these checks never export facts or certify publication.</summary>
public sealed class ProjectionRuntimeCompositionTests
{
    [Fact]
    public void RepeatedOwnerSetupKeepsOneIdenticalTypedProtocolRegistration()
    {
        var services = new ServiceCollection();
        services.AddRoutingSetup();
        services.AddRoutingSetup();
        services.AddProjectionEpochInfrastructure();
        Assert.Single(services, x => x.ServiceType == typeof(IFrozenReferenceExporter));
        Assert.Single(services, x => x.ServiceType == typeof(IOwnerExpectedProjectionBuilder));
        Assert.Single(services, x => x.ServiceType == typeof(IOwnerActualProjectionReader));
    }

    [Fact]
    public void DifferentImplementationsAndLifetimesRemainVisibleToClosedPreflight()
    {
        var services = new ServiceCollection();
        services.AddScoped<IFrozenReferenceExporter, RoutingFrozenReferenceExporter>();
        services.AddScoped<IFrozenReferenceExporter, InventoryCommonFrozenReferenceExporter>();
        services.AddSingleton<IFrozenReferenceExporter, RoutingFrozenReferenceExporter>();
        services.AddProjectionEpochInfrastructure();
        Assert.Equal(3, services.Count(x => x.ServiceType == typeof(IFrozenReferenceExporter)));
    }

    [Fact]
    public void FactoriesAreNotCollapsedOrExecutedDuringDescriptorNormalization()
    {
        var services = new ServiceCollection();
        services.AddScoped<IFrozenReferenceExporter>(_ => throw new InvalidOperationException("Never resolve in metadata check."));
        services.AddScoped<IFrozenReferenceExporter>(_ => throw new InvalidOperationException("Never resolve in metadata check."));
        services.AddProjectionEpochInfrastructure();
        Assert.Equal(2, services.Count(x => x.ServiceType == typeof(IFrozenReferenceExporter)));
    }
}
