using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OberstoneERP.Setup;

public sealed record ProjectionDatasetBinding(Guid DatasetId, Guid OperationId, Guid TenantId, Guid GenerationId,
    string SourceManifestDigest, long Head, string ConsumerOwner, string ConsumerManifestDigest, long ClaimNumber)
{
    public void Validate()
    {
        if (DatasetId == Guid.Empty || OperationId == Guid.Empty || TenantId == Guid.Empty || GenerationId == Guid.Empty ||
            GenerationId == ProjectionGenerations.Legacy || !RebuildProofs.IsDigest(SourceManifestDigest) || Head < 0 ||
            string.IsNullOrWhiteSpace(ConsumerOwner) || !RebuildProofs.IsDigest(ConsumerManifestDigest) || ClaimNumber < 1)
            throw new InvalidOperationException("Invalid canonical projection dataset binding.");
    }
}
public sealed record ProjectionSourceContract(string Publisher, string ContractName, string SourceAlias);
public sealed record ProjectionFactDataset(ProjectionDatasetBinding Binding,
    IReadOnlyList<ProjectionSourceContract> Sources, long FrozenHead, int BatchSize = 100)
{
    public void Validate()
    {
        Binding.Validate();
        if (FrozenHead < 0 || FrozenHead > Binding.Head || BatchSize is < 1 or > 100 || Sources.Count is < 1 or > 100 ||
            Sources.DistinctBy(x => x.SourceAlias).Count() != Sources.Count || Sources.Any(x =>
                string.IsNullOrWhiteSpace(x.Publisher) || string.IsNullOrWhiteSpace(x.ContractName) || string.IsNullOrWhiteSpace(x.SourceAlias)))
            throw new InvalidOperationException("Invalid closed projection source dataset.");
    }
}
public enum ProjectionFactOrigin { AuthoritativeFrozen, DerivedFrozen, PostFreezeDelta }
/// <summary>Only a trusted sealed/bounded reader can supply this provenance. No event payload names are resolved here.</summary>
public sealed record FrozenProjectionFact<T>(T Fact, ProjectionFactOrigin Origin, long Position,
    string SourceAlias, Guid SealId, string PayloadDigest) where T : class;
public interface IFrozenProjectionFactReader
{
    IAsyncEnumerable<FrozenProjectionFact<T>> ReadAsync<T>(ProjectionFactDataset dataset, CancellationToken ct = default) where T : class;
}
public sealed record CanonicalProjectionKey(string Owner, string ProjectionKind, Guid TenantId, Guid CompanyId, Guid Id);
public sealed record CanonicalProjectionRow(CanonicalProjectionKey Key, long SourceVersion,
    DateTimeOffset SourceTimestamp, string SemanticJson);
public sealed record CanonicalProjectionEvidence(ProjectionDatasetBinding Binding, long RowCount, string Digest);
public interface IOwnerExpectedProjectionBuilder
{
    string Owner { get; }
    /// <summary>Closed publisher aliases declared by the owner, never inferred from feature types.</summary>
    IReadOnlyList<ProjectionSourceContract> SourceContracts => throw new InvalidOperationException("MissingOwnerProjectionSourceManifest");
    Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset, CancellationToken ct = default);
}
public interface IOwnerActualProjectionReader
{
    string Owner { get; }
    Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default);
}
/// <summary>Required future infrastructure SPI. Owners must not infer AppliedThrough from the required head or row count.</summary>
public sealed record ProjectionProgressEvidence(ProjectionDatasetBinding Binding, long AppliedThrough, string ProofDigest);
public interface IProjectionProgressEvidenceReader
{
    Task<ProjectionProgressEvidence> ReadAsync(ProjectionDatasetBinding binding, CancellationToken ct = default);
}

public static class ProjectionCanonicalEvidence
{
    public static string StableJson<T>(T fields)
    {
        using var document = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(fields));
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output)) Write(document.RootElement, writer);
        return Encoding.UTF8.GetString(output.ToArray());
    }
    private static void Write(JsonElement element, Utf8JsonWriter writer)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in element.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal))
            { writer.WritePropertyName(property.Name); Write(property.Value, writer); }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray(); foreach (var item in element.EnumerateArray()) Write(item, writer); writer.WriteEndArray();
        }
        else element.WriteTo(writer);
    }
    public static CanonicalProjectionEvidence Summarize(ProjectionDatasetBinding binding,
        IEnumerable<CanonicalProjectionRow> rows, CancellationToken ct = default)
    {
        binding.Validate(); ct.ThrowIfCancellationRequested();
        var ordered = rows.OrderBy(x => Key(x.Key), StringComparer.Ordinal).ToArray();
        if (ordered.Select(x => x.Key).Distinct().Count() != ordered.Length) throw new InvalidOperationException("Canonical row key collision.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var row in ordered)
        {
            ct.ThrowIfCancellationRequested();
            if (row.Key.Owner != binding.ConsumerOwner || row.Key.TenantId != binding.TenantId || row.Key.Id == Guid.Empty ||
                string.IsNullOrWhiteSpace(row.Key.ProjectionKind) || row.SourceVersion < 1 || row.SourceTimestamp == default)
                throw new InvalidOperationException("Invalid canonical projection identity or source audit.");
            using var semantic = JsonDocument.Parse(row.SemanticJson);
            if (semantic.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Canonical projection fields must be an object.");
            var bytes = Encoding.UTF8.GetBytes(StableJson(new { row.Key, row.SourceVersion,
                SourceTimestamp = StorageAuditPrecision(row.SourceTimestamp).ToString("O"), Fields = semantic.RootElement }));
            // Length framing prevents concatenation ambiguity; canonical row order is semantic, not storage/provider order.
            hash.AppendData(Encoding.UTF8.GetBytes(bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":"));
            hash.AppendData(bytes);
        }
        return new(binding, ordered.LongLength, Convert.ToHexString(hash.GetHashAndReset()));
    }
    /// <summary>Match the existing EF DateTimeOffsetToBinaryConverter's 100-microsecond precision.
    /// This affects evidence comparison only; sealed event timestamps and payload hashes remain exact.</summary>
    public static DateTimeOffset StorageAuditPrecision(DateTimeOffset timestamp)
    {
        var ticks = timestamp.UtcTicks;
        return new DateTimeOffset(ticks - ticks % 1000, TimeSpan.Zero);
    }
    private static string Key(CanonicalProjectionKey key) => StableJson(new { key.Owner, key.ProjectionKind,
        TenantId = key.TenantId.ToString("D"), CompanyId = key.CompanyId.ToString("D"), Id = key.Id.ToString("D") });
}
