using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Setup.IntegrationTests;

public sealed class CanonicalStoragePrecisionTests
{
    [Fact]
    public void SourceAuditEvidenceMatchesExistingBinaryStoragePrecisionWithoutRewritingSource()
    {
        var timestamp = new DateTimeOffset(2026, 5, 7, 12, 34, 56, TimeSpan.Zero).AddTicks(4533823);
        var original = timestamp;
        var converter = new DateTimeOffsetToBinaryConverter();
        var stored = converter.ConvertFromProviderTyped(converter.ConvertToProviderTyped(timestamp));
        Assert.NotEqual(timestamp, stored);
        Assert.Equal(stored, ProjectionCanonicalEvidence.StorageAuditPrecision(timestamp));
        Assert.Equal(original, timestamp);
        Assert.Equal(Digest(timestamp), Digest(stored));
        Assert.NotEqual(Digest(timestamp), Digest(stored.AddTicks(1000)));
    }

    [Fact]
    public void EquivalentOffsetsHaveTheSameCanonicalAuditEvidence()
    {
        var utc = new DateTimeOffset(2026, 5, 7, 12, 34, 56, TimeSpan.Zero).AddTicks(1234567);
        Assert.Equal(Digest(utc), Digest(utc.ToOffset(TimeSpan.FromHours(5.5))));
        Assert.Equal(TimeSpan.Zero, ProjectionCanonicalEvidence.StorageAuditPrecision(utc.ToOffset(TimeSpan.FromHours(-7))).Offset);
    }

    private static string Digest(DateTimeOffset timestamp)
    {
        // Fixed IDs bind both comparisons to exactly the same immutable dataset.
        var tenant = Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661301");
        var binding = new ProjectionDatasetBinding(Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661302"),
            Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661303"), tenant,
            Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661304"), new string('A', 64), 10,
            "Inventory.Common", new string('B', 64), 1);
        var row = new CanonicalProjectionRow(new("Inventory.Common", "Part", tenant,
            Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661305"), Guid.Parse("B80DF2D5-1380-4D60-9138-3F53FD661306")),
            5, timestamp, "{\"PartNumber\":\"P-1\",\"IsActive\":true}");
        return ProjectionCanonicalEvidence.Summarize(binding, [row]).Digest;
    }
}
