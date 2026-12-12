using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OberstoneERP.Setup.Client;

public sealed record Result<T>(HttpStatusCode Status, T? Value, string? ETag, string? Location,
    string? CorrelationId, string? RawBody, TimeSpan? RetryAfter);

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, bool HasMore);

// Only the common option shape is modeled; owner-specific fields are preserved, not interpreted.
public sealed record SetupOption(Guid Id, string Code, string Name, long Version, bool IsSelectable, string? Reason)
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; init; }
}

// Metadata varies by owner. No generated universal schema is implied.
public sealed class SetupMetadata
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? Fields { get; init; }
}

public sealed class SetupClientOptions
{
    public int MaximumResponseBytes { get; init; } = 1024 * 1024;
    public bool CaptureRawBody { get; init; }
    public JsonSerializerOptions? JsonOptions { get; init; }
}

public sealed class PollOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan Interval { get; init; } = TimeSpan.FromMilliseconds(250);
    public TimeSpan MaximumRetryAfter { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan RetryAfterBudget { get; init; } = TimeSpan.FromSeconds(15);
}

public enum PollDecision { Continue, Succeeded, Rejected }
public sealed record PollResult<T>(PollDecision Decision, Result<T> Last);

public sealed class ResponseTooLargeException(int maximumBytes) : IOException($"Setup response exceeds {maximumBytes} bytes.")
{
    public int MaximumBytes { get; } = maximumBytes;
}

public sealed class ApiProblemException : HttpRequestException
{
    internal ApiProblemException(HttpStatusCode status, string? code, string? field, string? correlationId,
        JsonElement? errors, JsonElement? problem, string rawBody)
        : base($"Setup API returned {(int)status}{(code is null ? "" : $" ({code})") }.", null, status)
    { Status = status; Code = code; Field = field; CorrelationId = correlationId; Errors = errors; Problem = problem; RawBody = rawBody; }
    public HttpStatusCode Status { get; }
    public string? Code { get; }
    public string? Field { get; }
    public string? CorrelationId { get; }
    public JsonElement? Errors { get; }
    public JsonElement? Problem { get; }
    // Always captured for HTTP errors, within the same response limit, including non-JSON errors.
    public string RawBody { get; }
}

/// <summary>An immutable command snapshot; send this same instance again after an ambiguous network failure.</summary>
public sealed class SerializedRequest
{
    private readonly byte[]? body;
    internal SerializedRequest(HttpMethod method, string path, string key, string? etag, byte[]? body)
    { Method = method; Path = path; IdempotencyKey = key; ETag = etag; this.body = body; }
    public HttpMethod Method { get; }
    public string Path { get; }
    public string IdempotencyKey { get; }
    public string? ETag { get; }
    public string? ContentType => body is null ? null : "application/json; charset=utf-8";
    internal HttpRequestMessage CreateMessage()
    {
        var message = new HttpRequestMessage(Method, Path);
        message.Headers.Add("Idempotency-Key", IdempotencyKey);
        if (ETag is not null) message.Headers.Add("If-Match", ETag);
        if (body is not null)
        {
            // Fresh content and private copy protect the snapshot even from a caller-supplied handler.
            message.Content = new ByteArrayContent((byte[])body.Clone());
            message.Content.Headers.ContentType = new("application/json") { CharSet = "utf-8" };
        }
        return message;
    }
}
