# Lightweight Setup client SDK (no UI)

The standalone [SDK project](../src/BuildingBlocks/OberstoneERP.Setup.Client/OberstoneERP.Setup.Client.csproj) targets .NET 11 only (`net11.0`) with nullable/implicit usings, no packages, framework references, server implementation dependencies, provisioning or database access. Namespace: `OberstoneERP.Setup.Client`. It is a generic typed HTTP transport, **not a generated, fully typed module SDK**. Supply DTOs matching the owning API, or use `JsonElement`. In particular Costing commands use `{ "values": { ... } }`, not a universal v1 save body.

## HttpClient and scope

```csharp
using OberstoneERP.Setup.Client;
using System.Net.Http.Headers;
using System.Text.Json;

// Caller creates/disposes this client and manages credentials and handlers.
using var http = new HttpClient { BaseAddress = new Uri("https://erp.example/") };
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
var setup = new SetupApiClient(http);
```

SDK construction does not dispose or mutate the supplied client. The caller owns BaseAddress, authorization, decompression, redirect and timeout policies. Keep its BaseAddress stable; do not inject handlers which rewrite routes/body/headers between attempts. Consider disabling automatic redirects on the supplied handler when credentials must never leave the API authority. The SDK accepts `/api/v1/...` or `api/v1/...` paths, rejecting absolute URLs, `//` authorities, arbitrary schemes, backslashes, fragments and traversal before HTTP. Relative paths resolve normally against BaseAddress; a root BaseAddress avoids accidental prefixes. Response `Location` is preserved, never automatically followed; validate it before passing it back as a route.

Scope is exclusively the server's trusted claim-derived identity. This library creates no scope headers, permissions, development keys, tokens, or automatic 401 refresh. The deployment/authentication/permission contract remains in the [existing client guide](Setup-Client-Guide.md).

## Public API

All network methods accept `CancellationToken`; all paths are supplied explicitly, never guessed from suffixes.

| Method | Contract |
|---|---|
| `GetAsync<T>`, `GetDetailAsync<T>` | GET with no request body/buffering; typed owner response |
| `GetListAsync<T>` | GET returning `Result<PageResult<T>>` (`items`, `page`, `pageSize`, `hasMore`) |
| `GetOptionsAsync<T>`, `GetHydrateAsync<T>` | Explicit GET routes, caller chooses response DTO |
| `GetMetadataAsync<T>` / nongeneric overload | Explicit GET, typed DTO or extensible `SetupMetadata` |
| `ReadOnlyPostAsync<T,TBody>` | Explicit caller assertion of read-only semantics; no key |
| `PostOptionsAsync<T,TBody>`, `PostHydrateAsync<T,TBody>`, `PostMetadataAsync<T,TBody>`, `PreviewAsync<T,TBody>` | Public semantic read-only POST methods; they do not assert those routes exist on every owner |
| `PostAsync<T,TBody>` | Command/create POST; required caller key, optional strong ETag for commands requiring it |
| `PutAsync<T,TBody>`, `DeleteAsync<T>` | Required caller key **and** canonical strong ETag |
| `PreparePost`, `PreparePut`, `PrepareDelete` | Immutable `SerializedRequest` snapshot; same preconditions as the corresponding send method |
| `SendAsync<T>(SerializedRequest)` | One attempt, fresh HTTP message, unchanged snapshot bytes/key/path/query/content type/ETag |
| `PollAsync<T>` | Bounded GET polling, caller predicate returns `Continue`, `Succeeded`, or `Rejected` |
| `WithQuery(path, (name,value)...)` | `Uri.EscapeDataString` on each name/value; null values omitted; order/duplicates preserved |
| `FormatETag(long)`, `ParseETag(string)` | Positive Int64 only; canonical quoted decimal, e.g. `"7"` |

The client deliberately requires stable caller keys for **all** mutation helpers. The server mandates keys for mutating POST; PUT/DELETE permit optional keys, and the SDK supplies them for safe replay. Supply one nonblank printable ASCII key, at most 200 characters, assigned/persisted by the caller when the logical command is created. There is no key generation and no automatic mutation/network retry. Semantic 409/412/428/403 and all other HTTP errors propagate without retry. Read-only POST must not be used for deliberate evidence capture/publication, even if the route sounds like a preview; use a keyed command as required by that owner's contract.

ETag overloads accepting `long` do not infer a version from any response. String overloads reject weak, wildcard, unquoted, zero, negative, noncanonical/leading-zero, overflow and multi-value headers before HTTP. A POST's optional ETag must also be canonical if supplied. Missing ETag on a command which needs one remains a server 428; the client cannot infer owner command requirements.

### Results, JSON and errors

`Result<T>` preserves `Status` (`HttpStatusCode`), `Value`, exact `ETag`, `Location`, `CorrelationId`, optional `RawBody`, and `RetryAfter`. Correlation comes from `X-Correlation-ID` / `Correlation-ID` or the JSON `correlationId`; Problem Details' own correlation wins on errors. No owner clock is cached or conflated. Empty/204 responses safely produce default `Value`; value-type DTOs therefore receive their default value.

Default JSON is `JsonSerializerDefaults.Web` plus string enum conversion. `SetupClientOptions.JsonOptions` replaces these defaults; it is copied/frozen on construction. Bodies are serialized once to UTF-8 `application/json; charset=utf-8`. Pass DTOs/`JsonElement` rather than a string containing pre-serialized JSON (a string is intentionally serialized as a JSON string). `SetupOption` models the common `id/code/name/version/isSelectable/reason` shape, preserving unknown fields in `Extra`; owners with another shape need another DTO. `SetupMetadata.Fields` preserves all owner fields as `JsonElement`, including year-dependent extras. Neither type claims full generated owner schemas.

`SetupClientOptions.MaximumResponseBytes` defaults to 1 MiB and can only be reduced. The bound applies during stream reads, including chunked/unknown-length responses, **not merely Content-Length**. Supply an HttpClient handler with automatic gzip decompression when needed: the bound is applied to that handler's decoded stream. The SDK does not decompress itself. Oversize success or HTTP-error bodies throw `ResponseTooLargeException`. JSON request payloads are also limited to 1 MiB. `CaptureRawBody` defaults false; when enabled successful raw UTF-8 JSON remains within the same limit.

HTTP failures throw `ApiProblemException`, preserving HTTP `Status`/`StatusCode`, exact JSON `Code`, `Field`, `Errors` (`JsonElement?`), `CorrelationId`, the full `Problem` (`JsonElement?`) and bounded `RawBody`. It does not invent codes for non-JSON failures. Malformed success JSON remains `JsonException`. Network failures and caller cancellation propagate normally.

## Purchased-stock lookup and hydration

```csharp
var metadata = await setup.GetMetadataAsync("api/v1/inventory/parts/metadata", ct);
var path = SetupApiClient.WithQuery("api/v1/inventory/parts/options",
    ("search", "Purchased & stock"), ("page", "1"), ("pageSize", "20"));
var options = await setup.GetOptionsAsync<PageResult<SetupOption>>(path, ct);
// Render/choose only using returned IsSelectable and Reason; never manufacture permission/readiness.

// This owner's hydration is GET, not POST. IDs are an encoded comma-separated query value.
var saved = await setup.GetHydrateAsync<PageResult<JsonElement>>(
    SetupApiClient.WithQuery("api/v1/inventory/parts/hydrate", ("ids", savedPartId.ToString())), ct);
// An owner which documents year-dependent metadata can use WithQuery(..., ("year", "2027"));
// query encoding does not assert that every owner supports a year filter.
```

These paths and common option shape are defined by [Items read APIs](../src/Modules/Inventory.Items/ReadSetupService.cs) and [Items endpoints](../src/Modules/Inventory.Items/SetupEndpoints.cs). Use metadata's owner lookup routes for dependent UOM/site/warehouse selectors. Purchasing, accounting and costing eligibility is observed exact-source evidence, not permission invented by this SDK.

## Child mutation and ETag refresh

```csharp
var parentPath = $"api/v1/inventory/parts/{partId}";
var parent = await setup.GetDetailAsync<JsonElement>(parentPath, ct);
// sitePolicyBody must match the owner's PolicySave schema, not a guessed universal DTO.
var child = await setup.PostAsync<JsonElement, object>(parentPath + "/sites",
    sitePolicyBody, persistedSiteCommandKey, parent.ETag!, ct);

// Child changes can advance the parent. A child body's Version/ETag need not be its parent's.
parent = await setup.GetDetailAsync<JsonElement>(parentPath, ct);
// Use parent.ETag for the next parent-aggregate command.
```

If an owner explicitly returns a new parent version as separate evidence, preserve it as that owner's field; do not treat a child's `version`, operation's `expectedVersion`, or another owner's `sourceVersion` as a replacement parent ETag. Obtain the owning detail before the next child/activation/release command. The SDK never captures arbitrary response `version` into hidden concurrency state.

## Stable command retry

```csharp
// Persist this logical command key before the first attempt; do not generate it per attempt.
var command = setup.PreparePost(parentPath + "/activate", new { },
    persistedActivationKey, parent.ETag!);
try
{
    var activated = await setup.SendAsync<JsonElement>(command, ct);
}
catch (HttpRequestException error) when (error is not ApiProblemException)
{
    // Caller decides whether/when an ambiguous network failure merits another attempt.
    // Reuse this immutable instance; no reserialization, new key or edited ETag.
    var replay = await setup.SendAsync<JsonElement>(command, ct);
}
```

The immutable snapshot is in-memory, not a durable command store. Across process restarts the caller must persist/reconstruct identical request bytes, path/query, content type and precondition with the same key; do not assume reserializing a modified DTO/options reproduces the command. Existing server [write middleware](../OberstoneERP/Setup/SetupMiddleware.cs) hashes method/path separately, and query/content type/If-Match/body bytes in the request digest. A same-key changed command is a 409, not a retry strategy. On stale 412 reload/reconcile and create a **new** logical command/key if changing its precondition.

## Polling readiness and durable operations

```csharp
// Generic GET polling of exact purchased-stock readiness evidence (sample predicate).
var evidencePath = SetupApiClient.WithQuery("api/v1/inventory/parts/references",
    ("partId", partId.ToString()), ("pageSize", "100"));
var observed = await setup.PollAsync<PageResult<JsonElement>>(evidencePath, result =>
{
    var rows = result.Value!.Items;
    bool ExactReady(string kind) => rows.Any(x =>
        x.GetProperty("kind").GetString() == kind &&
        x.GetProperty("partSourceVersion").GetInt64() == expectedPartVersion &&
        x.GetProperty("isReady").GetBoolean());
    return ExactReady("Accounting") && ExactReady("Costing")
        ? PollDecision.Succeeded : PollDecision.Continue;
}, new PollOptions { Timeout = TimeSpan.FromSeconds(30), Interval = TimeSpan.FromMilliseconds(250) }, ct);
```

This sample checks only the two exact-source clocks; the real purchased journey must also match effective date, site/warehouse, policy identity, unambiguous costing evidence and the owner's validation before activation. For null/missing fields adapt the DTO/predicate to the actual shape. A successful write/202 is not consumer completion. After activation, its new source version must be revalidated and corresponding finance/costing evidence observed again. See the [full purchased HTTP journey](../tests/OberstoneERP.Setup.IntegrationTests/PurchasedPartJourneyTests.cs).

For a durable operation, pass its **documented GET route** and a predicate using the actual owner operation status/source vector: `Succeeded` is terminal success; `Rejected`, `Failed`, or `TimedOut` should return `Rejected`; pending/`WaitingForReferences` continues. Terminal vocabulary differs by owner; it is intentionally not guessed by the SDK. [Engineering operation contracts](../src/Modules/Manufacturing.Engineering/SetupModels.cs) preserve target ID, expected version, evidence, issues, deadline and correlation. A terminal rejection returns `PollResult<T>` with the last result, not a hidden retry or exception. HTTP error bodies still throw `ApiProblemException` immediately.

`PollOptions` defaults: timeout 30 s, interval 250 ms, maximum Retry-After 5 s, cumulative Retry-After budget 15 s. Positive Retry-After values are capped; their capped durations consume the budget, and exhaustion throws `TimeoutException`. Delay is the larger of interval and capped Retry-After. Linked cancellation bounds the entire operation including HTTP/stream reads; deadline expiry throws `TimeoutException`, caller cancellation stays `OperationCanceledException`. No HTTP error, network failure or semantic rejection is automatically retried. Repeated successful GETs are observation, not mutation/replay.

## Verification

The standalone SDK builds with:

```powershell
dotnet build src/BuildingBlocks/OberstoneERP.Setup.Client/OberstoneERP.Setup.Client.csproj
```

The new [fake-handler tests](../tests/OberstoneERP.Setup.IntegrationTests/SetupApiClientTests.cs) cover JSON/header/source preservation, exact problems including 428/412, same-key/byte replay, strict ETags, hostile URLs, explicit read-only bodies, query/year metadata, decoded streaming limits, cancellation and bounded terminal/progress polling. They require only an SDK project reference from the parent-maintained test project; they create no TestApplication, model, database or business seed.

```powershell
dotnet run --project tests/OberstoneERP.Setup.IntegrationTests/OberstoneERP.Setup.IntegrationTests.csproj -- --filter SetupApiClientTests
```
