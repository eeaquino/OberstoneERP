using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using System.Security.Cryptography;

namespace OberstoneERP.Modules.Finance.Common.ValueGeneration;

/// <summary>
/// Generates UUID v7 (timestamp-ordered sequential GUIDs) for improved database index performance.
/// UUID v7 uses a 48-bit Unix timestamp in the most significant bits, making values naturally
/// sortable by creation time, which reduces index fragmentation compared to random UUID v4.
/// </summary>
public class SequentialGuidGenerator : ValueGenerator<Guid>
{
    /// <summary>
    /// Singleton instance for reuse across all entity types.
    /// </summary>
    public static readonly SequentialGuidGenerator Instance = new();

    /// <summary>
    /// Generates a new UUID v7 value. Thread-safe.
    /// </summary>
    public override Guid Next(EntityEntry entry)
    {
        return CreateUuidV7();
    }

    /// <summary>
    /// GUID values are generated on the client side before SaveChanges,
    /// so they are not temporary.
    /// </summary>
    public override bool GeneratesTemporaryValues => false;

    /// <summary>
    /// Creates a UUID v7 compliant GUID.
    /// Layout (RFC 9562):
    /// - Bytes 0-5:  48-bit Unix timestamp (milliseconds), big-endian
    /// - Byte 6:     Top 4 bits = 0x7 (version), bottom 4 bits = random
    /// - Byte 7:     Random
    /// - Byte 8:     Top 2 bits = 0b10 (variant), bottom 6 bits = random  
    /// - Bytes 9-15: Random
    /// </summary>
    public static Guid CreateUuidV7()
    {
        // Get current Unix timestamp in milliseconds
        long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // 16 bytes for the GUID
        Span<byte> bytes = stackalloc byte[16];

        // Fill bytes 6-15 with cryptographically random data
        RandomNumberGenerator.Fill(bytes[6..]);

        // Write 48-bit timestamp into bytes 0-5 (big-endian)
        bytes[0] = (byte)(timestamp >> 40);
        bytes[1] = (byte)(timestamp >> 32);
        bytes[2] = (byte)(timestamp >> 24);
        bytes[3] = (byte)(timestamp >> 16);
        bytes[4] = (byte)(timestamp >> 8);
        bytes[5] = (byte)timestamp;

        // Set version to 7 (top 4 bits of byte 6 = 0x7, preserve bottom 4 random bits)
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x70);

        // Set variant to 10xx (top 2 bits of byte 8 = 0b10, preserve bottom 6 random bits)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes);
    }
}