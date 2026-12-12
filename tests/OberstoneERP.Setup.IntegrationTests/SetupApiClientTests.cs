using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using OberstoneERP.Setup.Client;
using Xunit;

namespace OberstoneERP.Tests;

public sealed class SetupApiClientTests
{
    [Fact]
    public async Task JsonAndSourceHeadersRemainUnchanged()
    {
        using var handler = new FakeHandler((_, _) =>
        {
            var response = Json("{\"name\":\"Ångström\",\"state\":\"Approved\",\"version\":7,\"sourceVersion\":42}", HttpStatusCode.Created);
            response.Headers.TryAddWithoutValidation("ETag", "\"7\"");
            response.Headers.TryAddWithoutValidation("Location", "/api/v1/inventory/parts/part-id");
            response.Headers.TryAddWithoutValidation("X-Correlation-ID", "trace-exact");
            return Task.FromResult(response);
        });
        using var http = Http(handler);
        var client = new SetupApiClient(http, new() { CaptureRawBody = true });
        var result = await client.GetDetailAsync<Detail>("/api/v1/inventory/parts/part-id");
        Assert.Equal(HttpStatusCode.Created, result.Status);
        Assert.Equal("Ångström", result.Value!.Name);
        Assert.Equal(State.Approved, result.Value.State);
        Assert.Equal(42L, result.Value.SourceVersion);
        Assert.Equal("\"7\"", result.ETag);
        Assert.Equal("/api/v1/inventory/parts/part-id", result.Location);
        Assert.Equal("trace-exact", result.CorrelationId);
        Assert.Contains("sourceVersion", result.RawBody!);
    }

    [Theory]
    [InlineData(428, "IdempotencyKeyRequired")]
    [InlineData(412, "ConcurrencyConflict")]
    [InlineData(403, "PermissionDenied")]
    [InlineData(409, "IdempotencyConflict")]
    public async Task ExactProblemIsExposedAndNeverRetried(int status, string code)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Json($"{{\"code\":\"{code}\",\"field\":\"partId\",\"errors\":{{\"partId\":[\"Exact owner error\"]}},\"correlationId\":\"exact-correlation\"}}", (HttpStatusCode)status)));
        using var http = Http(handler);
        var client = new SetupApiClient(http);
        var error = await Assert.ThrowsAsync<ApiProblemException>(() => client.PollAsync<JsonElement>("api/v1/status", _ => PollDecision.Continue));
        Assert.Equal((HttpStatusCode)status, error.Status);
        Assert.Equal((HttpStatusCode)status, error.StatusCode);
        Assert.Equal(code, error.Code);
        Assert.Equal("partId", error.Field);
        Assert.Equal("exact-correlation", error.CorrelationId);
        Assert.Equal("Exact owner error", error.Errors!.Value.GetProperty("partId")[0].GetString());
        Assert.Contains(code, error.RawBody);
        Assert.Equal(1, handler.Count);
    }

    [Fact]
    public async Task PreparedMutationReplaysIdenticalBytesKeyAndPreconditionAfterNetworkFailure()
    {
        var bodies = new List<byte[]>(); var keys = new List<string>(); var tags = new List<string>(); var paths = new List<string>();
        using var handler = new FakeHandler(async (request, ct) =>
        {
            bodies.Add(await request.Content!.ReadAsByteArrayAsync(ct));
            keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            tags.Add(request.Headers.GetValues("If-Match").Single());
            paths.Add(request.RequestUri!.PathAndQuery);
            Assert.Equal("application/json; charset=utf-8", request.Content.Headers.ContentType!.ToString());
            if (bodies.Count == 1) throw new HttpRequestException("Ambiguous connection failure");
            return Json("{\"version\":8}");
        });
        using var http = Http(handler);
        var settings = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var client = new SetupApiClient(http, new() { JsonOptions = settings });
        var body = new Dictionary<string, object> { ["values"] = new { Name = "Original" } };
        var prepared = client.PreparePost("api/v1/part-costing-policies?year=2027", body, "persisted-caller-command-123", 7L);
        body["values"] = new { Name = "CHANGED" };
        settings.PropertyNamingPolicy = null;
        await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync<JsonElement>(prepared));
        Assert.Equal(1, handler.Count);
        var replay = await client.SendAsync<JsonElement>(prepared);
        Assert.Equal(8, replay.Value.GetProperty("version").GetInt32());
        Assert.Equal(bodies[0], bodies[1]);
        Assert.Equal(keys[0], keys[1]); Assert.Equal(tags[0], tags[1]); Assert.Equal(paths[0], paths[1]);
        Assert.Contains("\"values\":{\"name\":\"Original\"}", Encoding.UTF8.GetString(bodies[1]));
    }

    [Theory]
    [InlineData("W/\"7\"")]
    [InlineData("7")]
    [InlineData("\"0\"")]
    [InlineData("\"-7\"")]
    [InlineData("\"07\"")]
    [InlineData("\"+7\"")]
    [InlineData("\"7\",\"8\"")]
    [InlineData(" \"7\"")]
    [InlineData("\"9223372036854775808\"")]
    public async Task InvalidETagNeverSends(string etag)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Json("{}")));
        using var http = Http(handler); var client = new SetupApiClient(http);
        await Assert.ThrowsAsync<ArgumentException>(() => client.PutAsync<JsonElement, object>("api/v1/items/1", new { }, "stable", etag));
        await Assert.ThrowsAsync<ArgumentException>(() => client.DeleteAsync<JsonElement>("api/v1/items/1", "stable", etag));
        Assert.Equal(0, handler.Count);
    }

    [Fact]
    public async Task PositiveVersionAndEmptyDeleteAreSafe()
    {
        using var handler = new FakeHandler((request, _) =>
        {
            Assert.Equal("\"9223372036854775807\"", request.Headers.GetValues("If-Match").Single());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        var result = await client.DeleteAsync<Detail>("api/v1/items/1", "caller-delete", long.MaxValue);
        Assert.Null(result.Value); Assert.Equal(HttpStatusCode.NoContent, result.Status);
        Assert.Equal(7L, SetupApiClient.ParseETag("\"7\""));
        Assert.Throws<ArgumentOutOfRangeException>(() => SetupApiClient.FormatETag(0));
    }

    [Theory]
    [InlineData("https://evil.example/api/v1/parts")]
    [InlineData("//evil.example/api/v1/parts")]
    [InlineData("\\\\evil.example\\api\\v1")]
    [InlineData("file:///api/v1/parts")]
    [InlineData("mailto:api/v1/parts")]
    [InlineData("api/v1/../../secret")]
    [InlineData("api/v1/%2e%2e/secret")]
    [InlineData("api/v1/%5csecret")]
    [InlineData("/outside")]
    public async Task HostilePathsNeverReachAuthenticatedHandler(string path)
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Json("{}")));
        using var http = Http(handler); http.DefaultRequestHeaders.Authorization = new("Bearer", "secret");
        var client = new SetupApiClient(http);
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetAsync<JsonElement>(path));
        Assert.Throws<ArgumentException>(() => client.PreparePost(path, new { }, "stable"));
        Assert.Equal(0, handler.Count);
    }

    [Fact]
    public async Task ReadOnlyIsExplicitAndBodyIsNotDoubleSerialized()
    {
        using var handler = new FakeHandler(async (request, ct) =>
        {
            Assert.False(request.Headers.Contains("Idempotency-Key"));
            Assert.Equal("{\"ids\":[\"saved-id\"]}", await request.Content!.ReadAsStringAsync(ct));
            return Json("{\"items\":[],\"page\":1,\"pageSize\":20,\"hasMore\":false}");
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        var result = await client.PostHydrateAsync<PageResult<SetupOption>, object>("api/v1/uoms/hydrate", new { Ids = new[] { "saved-id" } });
        Assert.Empty(result.Value!.Items);
        await Assert.ThrowsAsync<ArgumentException>(() => client.PostAsync<JsonElement, object>("api/v1/uoms", new { }, ""));
        Assert.Equal(1, handler.Count);
    }

    [Fact]
    public async Task MetadataYearAndEncodedQueryPreserveOwnerExtras()
    {
        var path = SetupApiClient.WithQuery("api/v1/metadata", ("year", "2027"), ("search", "A&B / +"), ("ignore", null));
        Assert.Equal("api/v1/metadata?year=2027&search=A%26B%20%2F%20%2B", path);
        using var handler = new FakeHandler((request, _) =>
        {
            Assert.Contains("year=2027", request.RequestUri!.Query);
            Assert.Null(request.Content);
            return Task.FromResult(Json("{\"year\":2027,\"ownerExtras\":{\"sourceVersion\":99}}"));
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        var result = await client.GetMetadataAsync(path);
        Assert.Equal(2027, result.Value!.Fields!["year"].GetInt32());
        Assert.Equal(99, result.Value.Fields["ownerExtras"].GetProperty("sourceVersion").GetInt32());
        Assert.Null(result.RawBody);
    }

    [Fact]
    public async Task ChunkedAndDecodedGzipResponseEnforceStreamingLimit()
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
            gzip.Write(Encoding.UTF8.GetBytes(new string('x', 1024 * 1024 + 1)));
        var data = compressed.ToArray();
        using var handler = new FakeHandler((_, _) =>
        {
            // Models the decoded stream supplied by a caller's AutomaticDecompression handler.
            var decoded = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            var response = new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StreamContent(decoded) };
            Assert.Null(response.Content.Headers.ContentLength);
            return Task.FromResult(response);
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        var error = await Assert.ThrowsAsync<ResponseTooLargeException>(() => client.GetAsync<JsonElement>("api/v1/status"));
        Assert.Equal(1024 * 1024, error.MaximumBytes);
    }

    [Fact]
    public async Task StreamingReadHonorsCancellation()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WaitingStream()) }));
        using var http = Http(handler); var client = new SetupApiClient(http);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync<JsonElement>("api/v1/status", cancellation.Token));
    }

    [Fact]
    public async Task PollObservesProgressAndExactSourceBeforeTerminalSuccess()
    {
        var index = 0;
        using var handler = new FakeHandler((_, _) => Task.FromResult(Json(++index == 1
            ? "{\"status\":\"WaitingForReferences\",\"sourceVersion\":7}"
            : "{\"status\":\"Succeeded\",\"sourceVersion\":8}")));
        using var http = Http(handler); var client = new SetupApiClient(http);
        var progress = new List<string>();
        var result = await client.PollAsync<JsonElement>("api/v1/operations/1", r =>
        {
            var status = r.Value.GetProperty("status").GetString()!; progress.Add(status);
            return status == "Succeeded" && r.Value.GetProperty("sourceVersion").GetInt32() == 8 ? PollDecision.Succeeded : PollDecision.Continue;
        }, new() { Interval = TimeSpan.FromMilliseconds(1) });
        Assert.Equal(PollDecision.Succeeded, result.Decision);
        Assert.Equal(new[] { "WaitingForReferences", "Succeeded" }, progress);
    }

    [Fact]
    public async Task PollSemanticRejectionReturnsImmediatelyAndTimeoutIsBounded()
    {
        using var handler = new FakeHandler((_, _) => Task.FromResult(Json("{\"status\":\"Rejected\"}")));
        using var http = Http(handler); var client = new SetupApiClient(http);
        var rejected = await client.PollAsync<JsonElement>("api/v1/status", _ => PollDecision.Rejected);
        Assert.Equal(PollDecision.Rejected, rejected.Decision); Assert.Equal(1, handler.Count);
        await Assert.ThrowsAsync<TimeoutException>(() => client.PollAsync<JsonElement>("api/v1/status", _ => PollDecision.Continue,
            new() { Timeout = TimeSpan.FromMilliseconds(20), Interval = TimeSpan.FromSeconds(1) }));
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PollAsync<JsonElement>("api/v1/status", _ => PollDecision.Continue, cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task PollRetryAfterCannotEscapeBudget()
    {
        using var handler = new FakeHandler((_, _) =>
        {
            var response = Json("{}"); response.Headers.RetryAfter = new(TimeSpan.FromHours(1)); return Task.FromResult(response);
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        await Assert.ThrowsAsync<TimeoutException>(() => client.PollAsync<JsonElement>("api/v1/status", _ => PollDecision.Continue,
            new() { MaximumRetryAfter = TimeSpan.FromSeconds(1), RetryAfterBudget = TimeSpan.Zero }));
        Assert.Equal(1, handler.Count);
    }

    [Fact]
    public async Task ChildMutationETagIsNotCachedAsAnyOtherOwnerVersion()
    {
        var call = 0;
        using var handler = new FakeHandler((request, _) =>
        {
            var response = Json(++call == 1 ? "{\"id\":\"child\",\"version\":2,\"parentVersion\":8}" : "{\"id\":\"parent\",\"version\":8}");
            response.Headers.TryAddWithoutValidation("ETag", call == 1 ? "\"2\"" : "\"8\""); return Task.FromResult(response);
        });
        using var http = Http(handler); var client = new SetupApiClient(http);
        var child = await client.PostAsync<JsonElement, object>("api/v1/inventory/parts/parent/sites", new { }, "child-command", 7L);
        var parent = await client.GetDetailAsync<JsonElement>("api/v1/inventory/parts/parent");
        Assert.Equal("\"2\"", child.ETag); Assert.Equal("\"8\"", parent.ETag);
        Assert.Equal(8, child.Value.GetProperty("parentVersion").GetInt32());
    }

    private enum State { Draft, Approved }
    private sealed record Detail(string Name, State State, long Version, long SourceVersion);
    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpClient Http(HttpMessageHandler handler) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://setup.example/") };
    private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) { Count++; return send(request, cancellationToken); }
    }
    private sealed class WaitingStream : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); return 0; }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
