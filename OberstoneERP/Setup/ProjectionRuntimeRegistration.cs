using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.Core.Serialization;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Registers infrastructure, not complete owner rebuild capabilities or automatic database updates.</summary>
public static class ProjectionRuntimeRegistration
{
    public static IServiceCollection AddProjectionEpochInfrastructure(this IServiceCollection services)
    {
        // Full-host composition may invoke an owner's setup registration twice. Normalize only
        // identical typed descriptors; different implementations/factories remain visible so
        // closed owner/contract preflight rejects conflicts rather than choosing a winner.
        var protocolTypes = new HashSet<Type>
        {
            typeof(IFrozenReferenceExporter), typeof(IFrozenDerivedReferenceExporter),
            typeof(IOwnerExpectedProjectionBuilder), typeof(IOwnerActualProjectionReader)
        };
        var seen = new HashSet<(Type Service, Type Implementation, ServiceLifetime Lifetime)>();
        for (var index = 0; index < services.Count; index++)
        {
            var descriptor = services[index];
            if (descriptor.IsKeyedService || !protocolTypes.Contains(descriptor.ServiceType) ||
                descriptor.ImplementationType is not Type implementation) continue;
            if (!seen.Add((descriptor.ServiceType, implementation, descriptor.Lifetime)))
                services.RemoveAt(index--);
        }
        services.AddScoped<ProjectionEpochRuntime>(sp => new(
            sp.GetRequiredService<OberstoneDbContext>(), verifierFactory: () => sp.GetServices<IProjectionGenerationVerifier>(), services: sp));
        services.AddScoped<IProjectionExecutionContext>(sp => sp.GetRequiredService<ProjectionEpochRuntime>());
        services.AddScoped<IProjectionEpochRuntime>(sp => sp.GetRequiredService<ProjectionEpochRuntime>());
        services.AddScoped<IProjectionHandlerRegistry>(sp => new ProjectionHandlerRegistry(
            sp.GetServices<ProjectionHandlerRegistration>().Distinct()));
        services.AddScoped<FrozenContractRegistry>(sp => new FrozenContractRegistry(
            sp.GetServices<IFrozenReferenceExporter>().Concat(sp.GetServices<IFrozenDerivedReferenceExporter>())
                .SelectMany(x => x.ContractTypes).Distinct()));
        services.AddScoped<FrozenExportCoordinator>(sp => new(
            sp.GetRequiredService<OberstoneDbContext>(), sp.GetRequiredService<ProjectionEpochRuntime>(),
            sp.GetRequiredService<IEventSerializer>(), sp.GetRequiredService<FrozenContractRegistry>(),
            sp.GetServices<IFrozenReferenceExporter>(), sp.GetServices<IFrozenDerivedReferenceExporter>()));
        services.AddScoped<ProjectionReplayCoordinator>();
        services.AddSingleton<ProjectionFenceDrainCoordinator>();
        services.AddSingleton<ProjectionSourceOnlyPublicationCoordinator>();
        services.AddSingleton<IProjectionRebuildFinalizer, ProjectionRebuildFinalizationCoordinator>();
        services.AddSingleton<IProjectionRebuildBridge, ProjectionRebuildBridgeCoordinator>();
        services.AddSingleton<IProjectionRebuildSourceOnlyFinalEvidenceReader, ProjectionSourceOnlyPublicationFinalEvidenceReader>();
        services.AddSingleton<IProjectionRebuildLeaseGuard, ProjectionRebuildWorkerLeaseGuard>();
        services.AddScoped<ProjectionDatasetCoordinator>();
        services.AddScoped<IFrozenProjectionFactReader>(sp => sp.GetRequiredService<ProjectionDatasetCoordinator>());
        services.AddScoped<IProjectionProgressEvidenceReader>(sp => sp.GetRequiredService<ProjectionDatasetCoordinator>());
        // These adapters require genuine sealed datasets, independent owner recipes and durable
        // progress. Finance.Common is source-only and uses a separate publication policy.
        foreach (var owner in SetupComposition.Owners.Where(x => x != "Finance.Common"))
            services.AddScoped<IProjectionGenerationVerifier>(sp => new SealedProjectionGenerationVerifier(
                owner, sp.GetRequiredService<ProjectionDatasetCoordinator>(),
                sp.GetRequiredService<ProjectionEpochRuntime>(), sp));
        return services;
    }
}
