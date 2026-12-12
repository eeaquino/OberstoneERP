using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OberstoneERP.Setup.Client;

/// <summary>No authentication, automatic retry, route guessing or HttpClient ownership.</summary>
public sealed class SetupApiClient
{
    private readonly HttpClient http;
    private readonly JsonSerializerOptions json;
    private readonly int maximumBytes;
    private readonly bool captureRaw;

    public SetupApiClient(HttpClient httpClient, SetupClientOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        var baseUri = httpClient.BaseAddress;
        if (baseUri is null || !baseUri.IsAbsoluteUri || (baseUri.Scheme != "https" && baseUri.Scheme != "http"))
            throw new ArgumentException("Supply an HttpClient with an HTTP(S) BaseAddress.", nameof(httpClient));
        options ??= new();
        if (options.MaximumResponseBytes is < 1 or > 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(options), "Response limit must be between 1 byte and 1 MiB.");
        http = httpClient;
        maximumBytes = options.MaximumResponseBytes;
        captureRaw = options.CaptureRawBody;
        json = options.JsonOptions is null ? new(JsonSerializerDefaults.Web) : new(options.JsonOptions);
        if (options.JsonOptions is null) json.Converters.Add(new JsonStringEnumConverter());
        json.MakeReadOnly(populateMissingResolver: true);
    }

    public Task<Result<T>> GetAsync<T>(string path, CancellationToken cancellationToken = default) =>
        SendReadAsync<T>(HttpMethod.Get, path, null, cancellationToken);
    public Task<Result<T>> GetDetailAsync<T>(string path, CancellationToken cancellationToken = default) => GetAsync<T>(path, cancellationToken);
    public Task<Result<PageResult<T>>> GetListAsync<T>(string path, CancellationToken cancellationToken = default) => GetAsync<PageResult<T>>(path, cancellationToken);
    public Task<Result<T>> GetOptionsAsync<T>(string path, CancellationToken cancellationToken = default) => GetAsync<T>(path, cancellationToken);
    public Task<Result<T>> GetHydrateAsync<T>(string path, CancellationToken cancellationToken = default) => GetAsync<T>(path, cancellationToken);
    public Task<Result<T>> GetMetadataAsync<T>(string path, CancellationToken cancellationToken = default) => GetAsync<T>(path, cancellationToken);
    public Task<Result<SetupMetadata>> GetMetadataAsync(string path, CancellationToken cancellationToken = default) => GetAsync<SetupMetadata>(path, cancellationToken);

    /// <summary>Caller explicitly asserts this POST is read-only; never use for evidence capture/publication.</summary>
    public Task<Result<T>> ReadOnlyPostAsync<T, TBody>(string path, TBody body, CancellationToken cancellationToken = default) =>
        SendReadAsync<T>(HttpMethod.Post, path, Serialize(body), cancellationToken);
    public Task<Result<T>> PostOptionsAsync<T, TBody>(string path, TBody body, CancellationToken cancellationToken = default) => ReadOnlyPostAsync<T, TBody>(path, body, cancellationToken);
    public Task<Result<T>> PostHydrateAsync<T, TBody>(string path, TBody body, CancellationToken cancellationToken = default) => ReadOnlyPostAsync<T, TBody>(path, body, cancellationToken);
    public Task<Result<T>> PostMetadataAsync<T, TBody>(string path, TBody body, CancellationToken cancellationToken = default) => ReadOnlyPostAsync<T, TBody>(path, body, cancellationToken);
    public Task<Result<T>> PreviewAsync<T, TBody>(string path, TBody body, CancellationToken cancellationToken = default) => ReadOnlyPostAsync<T, TBody>(path, body, cancellationToken);

    public SerializedRequest PreparePost<TBody>(string path, TBody body, string idempotencyKey, string? etag = null) =>
        Prepare(HttpMethod.Post, path, Serialize(body), idempotencyKey, etag, false);
    public SerializedRequest PreparePost<TBody>(string path, TBody body, string idempotencyKey, long version) => PreparePost(path, body, idempotencyKey, FormatETag(version));
    public SerializedRequest PreparePut<TBody>(string path, TBody body, string idempotencyKey, string etag) =>
        Prepare(HttpMethod.Put, path, Serialize(body), idempotencyKey, etag, true);
    public SerializedRequest PreparePut<TBody>(string path, TBody body, string idempotencyKey, long version) => PreparePut(path, body, idempotencyKey, FormatETag(version));
    public SerializedRequest PrepareDelete(string path, string idempotencyKey, string etag) =>
        Prepare(HttpMethod.Delete, path, null, idempotencyKey, etag, true);
    public SerializedRequest PrepareDelete(string path, string idempotencyKey, long version) => PrepareDelete(path, idempotencyKey, FormatETag(version));

    public Task<Result<T>> PostAsync<T, TBody>(string path, TBody body, string idempotencyKey, string? etag = null, CancellationToken cancellationToken = default) =>
        SendAsync<T>(PreparePost(path, body, idempotencyKey, etag), cancellationToken);
    public Task<Result<T>> PostAsync<T, TBody>(string path, TBody body, string idempotencyKey, long version, CancellationToken cancellationToken = default) =>
        PostAsync<T, TBody>(path, body, idempotencyKey, FormatETag(version), cancellationToken);
    public Task<Result<T>> PutAsync<T, TBody>(string path, TBody body, string idempotencyKey, string etag, CancellationToken cancellationToken = default) =>
        SendAsync<T>(PreparePut(path, body, idempotencyKey, etag), cancellationToken);
    public Task<Result<T>> PutAsync<T, TBody>(string path, TBody body, string idempotencyKey, long version, CancellationToken cancellationToken = default) =>
        PutAsync<T, TBody>(path, body, idempotencyKey, FormatETag(version), cancellationToken);
    public Task<Result<T>> DeleteAsync<T>(string path, string idempotencyKey, string etag, CancellationToken cancellationToken = default) =>
        SendAsync<T>(PrepareDelete(path, idempotencyKey, etag), cancellationToken);
    public Task<Result<T>> DeleteAsync<T>(string path, string idempotencyKey, long version, CancellationToken cancellationToken = default) =>
        DeleteAsync<T>(path, idempotencyKey, FormatETag(version), cancellationToken);

    public async Task<Result<T>> SendAsync<T>(SerializedRequest command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidatePath(command.Path);
        using var request = command.CreateMessage();
        return await SendCoreAsync<T>(request, cancellationToken).ConfigureAwait(false);
    }

    public static string FormatETag(long version) => version > 0 ? $"\"{version.ToString(CultureInfo.InvariantCulture)}\"" : throw new ArgumentOutOfRangeException(nameof(version));
    public static long ParseETag(string etag)
    {
        if (etag is null || etag.Length < 3 || etag[0] != '"' || etag[^1] != '"' ||
            !long.TryParse(etag.AsSpan(1, etag.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
            value <= 0 || FormatETag(value) != etag)
            throw new ArgumentException("Expected a canonical strong positive integer ETag, e.g. \"7\".", nameof(etag));
        return value;
    }

    /// <summary>Escapes query names and values, preserves supplied order and duplicates.</summary>
    public static string WithQuery(string path, params (string Name, string? Value)[] values)
    {
        ValidatePath(path);
        var query = string.Join("&", values.Where(x => x.Value is not null).Select(x => $"{Uri.EscapeDataString(x.Name)}={Uri.EscapeDataString(x.Value!)}"));
        return query.Length == 0 ? path : path + (path.Contains('?') ? "&" : "?") + query;
    }

    /// <summary>Polls only GET. Predicate identifies success or semantic rejection using exact source evidence.</summary>
    public async Task<PollResult<T>> PollAsync<T>(string path, Func<Result<T>, PollDecision> decide,
        PollOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decide);
        ValidatePath(path);
        options ??= new();
        if (options.Timeout <= TimeSpan.Zero || options.Interval <= TimeSpan.Zero || options.MaximumRetryAfter < TimeSpan.Zero || options.RetryAfterBudget < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);
        var retryBudgetUsed = TimeSpan.Zero;
        try
        {
            while (true)
            {
                var result = await GetAsync<T>(path, timeout.Token).ConfigureAwait(false);
                var decision = decide(result);
                if (decision != PollDecision.Continue) return new(decision, result);
                var delay = options.Interval;
                if (result.RetryAfter is { } retryAfter && retryAfter > TimeSpan.Zero)
                {
                    var bounded = retryAfter > options.MaximumRetryAfter ? options.MaximumRetryAfter : retryAfter;
                    if (bounded > options.RetryAfterBudget - retryBudgetUsed) throw new TimeoutException("Setup polling Retry-After budget exhausted.");
                    retryBudgetUsed += bounded;
                    if (bounded > delay) delay = bounded;
                }
                await Task.Delay(delay, timeout.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        { throw new TimeoutException("Setup polling deadline expired."); }
    }

    private byte[] Serialize<TBody>(TBody body)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(body, json);
        if (bytes.Length > 1024 * 1024) throw new ArgumentException("Setup request exceeds 1 MiB.", nameof(body));
        return bytes;
    }
    private static SerializedRequest Prepare(HttpMethod method, string path, byte[]? bytes, string key, string? etag, bool requiresETag)
    {
        ValidatePath(path);
        if (string.IsNullOrWhiteSpace(key) || key.Length > 200 || key.Any(c => c < 32 || c > 126))
            throw new ArgumentException("Supply a stable nonblank ASCII Idempotency-Key of at most 200 characters.", nameof(key));
        if (requiresETag || etag is not null) ParseETag(etag!);
        return new(method, path, key, etag, bytes);
    }
    private static void ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("//", StringComparison.Ordinal) || path.Contains('\\') ||
            path.Contains('#') || path.Any(char.IsControl) || Uri.TryCreate(path.TrimStart('/'), UriKind.Absolute, out _))
            throw new ArgumentException("Use a same-authority api/v1 relative route, never an absolute URL.", nameof(path));
        var route = path.Split('?', 2)[0].TrimStart('/');
        var decoded = Uri.UnescapeDataString(route);
        if (!(route == "api/v1" || route.StartsWith("api/v1/", StringComparison.Ordinal)) ||
            decoded.Contains('\\') || decoded.Split('/').Any(s => s is "." or ".."))
            throw new ArgumentException("Use an api/v1 route without traversal segments.", nameof(path));
    }
    private async Task<Result<T>> SendReadAsync<T>(HttpMethod method, string path, byte[]? body, CancellationToken ct)
    {
        ValidatePath(path);
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        }
        return await SendCoreAsync<T>(request, ct).ConfigureAwait(false);
    }
    private async Task<Result<T>> SendCoreAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        var bytes = await ReadBoundedAsync(response.Content, ct).ConfigureAwait(false);
        var raw = Encoding.UTF8.GetString(bytes);
        var correlation = Header(response, "X-Correlation-ID") ?? Header(response, "Correlation-ID");
        if (!response.IsSuccessStatusCode)
        {
            JsonElement? problem = null;
            try { using var document = JsonDocument.Parse(bytes); problem = document.RootElement.Clone(); } catch (JsonException) { }
            throw new ApiProblemException(response.StatusCode, StringProperty(problem, "code"), StringProperty(problem, "field"),
                StringProperty(problem, "correlationId") ?? correlation, Property(problem, "errors"), problem, raw);
        }
        var value = bytes.Length == 0 || string.IsNullOrWhiteSpace(raw) ? default : JsonSerializer.Deserialize<T>(bytes, json);
        correlation ??= ExtractCorrelation(bytes);
        var retry = response.Headers.RetryAfter;
        var delay = retry?.Delta ?? (retry?.Date is { } date ? date - DateTimeOffset.UtcNow : (TimeSpan?)null);
        return new(response.StatusCode, value, Header(response, "ETag"), Header(response, "Location"), correlation, captureRaw ? raw : null, delay);
    }
    private async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, maximumBytes - (int)buffer.Length + 1)), ct).ConfigureAwait(false)) != 0)
        {
            if (buffer.Length + read > maximumBytes) throw new ResponseTooLargeException(maximumBytes);
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
        }
        return buffer.ToArray();
    }
    private static string? Header(HttpResponseMessage response, string name) => response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
    private static JsonElement? Property(JsonElement? value, string name) => value is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var property) ? property.Clone() : null;
    private static string? StringProperty(JsonElement? value, string name) => Property(value, name) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;
    private static string? ExtractCorrelation(byte[] bytes)
    {
        if (bytes.Length == 0) return null;
        try { using var document = JsonDocument.Parse(bytes); return StringProperty(document.RootElement, "correlationId"); } catch (JsonException) { return null; }
    }
}
