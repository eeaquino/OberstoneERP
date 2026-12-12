using Anoi.ModuleMessenger.Contracts;
using System.Security.Cryptography;
using System.Text;

namespace OberstoneERP.Setup;

public sealed record FrozenExportRequest(Guid OperationId, Guid ExportId, Guid TenantId, string Owner,
    Guid GenerationId, long ClaimNumber, int ChunkSize = 100);
public sealed record FrozenExportSummary(Guid ExportId, long CapturedSourceHead, long FactCount,
    long ChunkCount, string Digest);

/// <summary>
/// Owner implements source reads only, including authoritative tombstones and executable released facts.
/// Coordinator holds the owner's durable gate/snapshot transaction throughout this bounded export.
/// No existing HTTP export endpoint is an implementation of this interface by implication.
/// </summary>
public interface IFrozenReferenceExporter
{
    string Owner { get; }
    IReadOnlyCollection<Type> ContractTypes { get; }
    Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken cancellationToken);
}
/// <summary>Explicit second-wave exporter: resolves derived facts against the standby generation,
/// under a read-only trusted scope. A master exporter does not imply this capability.</summary>
public sealed record FrozenProjectionReadDependency(string Publisher, string ContractName, ProjectionImportKind Kind);
public interface IFrozenDerivedReferenceExporter : IFrozenReferenceExporter
{
    /// <summary>Owner-declared foreign projection inputs and minimum sealed phase required before export.
    /// Root validates these closed contracts and rejects cycles; it never guesses feature dependencies.</summary>
    IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies =>
        throw new InvalidOperationException("MissingDerivedProjectionReadDependencies");
}

public interface IFrozenReferenceWriter
{
    Task WriteAsync(IIntegrationEvent fact, string stableSourceKey, long sourceVersion, CancellationToken cancellationToken);
}

/// <summary>Closed publisher contract whitelist. Does not resolve names supplied by a caller.</summary>
public sealed class FrozenContractRegistry
{
    private readonly IReadOnlyDictionary<string, Type> byName;
    private readonly IReadOnlyDictionary<Type, string> byType;
    public FrozenContractRegistry(IEnumerable<Type> contractTypes)
    {
        var types = contractTypes.ToArray();
        if (types.Length == 0 || types.Any(t => t.IsAbstract || t.ContainsGenericParameters || !typeof(IIntegrationEvent).IsAssignableFrom(t)) ||
            types.Distinct().Count() != types.Length || types.Select(t => t.FullName).Distinct().Count() != types.Length)
            throw new InvalidOperationException("Frozen export contracts must be explicit, closed and unique.");
        byName = types.ToDictionary(t => t.FullName!, t => t, StringComparer.Ordinal);
        byType = types.ToDictionary(t => t, t => t.FullName!);
    }
    public Type Resolve(string serializationName) => byName.TryGetValue(serializationName, out var type) ? type :
        throw new InvalidOperationException("The frozen export contract is not registered.");
    public string Name(Type type) => byType.TryGetValue(type, out var name) ? name :
        throw new InvalidOperationException("The frozen export contract is not registered.");
    public bool Contains(Type type) => byType.ContainsKey(type);
}

public static class FrozenReferenceIdentity
{
    public static Guid EventId(Guid exportId, string owner, string sourceKey, long sourceVersion, string contractName)
    {
        if (exportId == Guid.Empty || string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(sourceKey) ||
            sourceKey.Length > 512 || sourceVersion <= 0 || string.IsNullOrWhiteSpace(contractName))
            throw new InvalidOperationException("Frozen facts need stable, versioned source identities.");
        // Structured encoding avoids delimiter ambiguity; namespace includes this exact export.
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { exportId, owner, sourceKey, sourceVersion, contractName });
        var hash = SHA256.HashData(bytes);
        return new Guid(hash.AsSpan(0, 16));
    }
    public static string FactHash(string contractName, Guid eventId, byte[] payload) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contractName + "\n" + eventId.ToString("D") + "\n" + Convert.ToHexString(SHA256.HashData(payload)))));
}
