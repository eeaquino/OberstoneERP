using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OberstoneERP.Infrastructure.Setup;
using OberstoneERP.Setup;
using Xunit;

namespace OberstoneERP.Tests;

/// <summary>Authentication service tests only; no application host, messaging relay or database is started.</summary>
public sealed class AuthenticationTests
{
    private const string DevelopmentKey = "test-only-development-key-at-least-32-characters";
    private const string SigningKey = "test-only-jwt-signing-key-at-least-32-characters";
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();

    [Fact]
    public void AuthenticatedScopeReadsClaimsAndIgnoresCallerHeaders()
    {
        var context = ScopedContext();
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        context.Request.Headers["X-Company-Id"] = Guid.NewGuid().ToString();
        context.Request.Headers["X-User-Id"] = Guid.NewGuid().ToString();
        var scope = Scope(context);
        Assert.Equal(Tenant, scope.TenantId);
        Assert.Equal(Company, scope.CompanyId);
        Assert.Equal(User, scope.UserId);
    }

    [Fact]
    public void UnauthenticatedClaimsNeverEstablishScopeOrPermissions()
    {
        var context = ScopedContext(authenticated: false);
        var scope = Scope(context);
        Assert.Equal(401, Assert.Throws<ApiException>(() => scope.TenantId).Status);
        Assert.Equal(401, Assert.Throws<ApiException>(() => scope.CompanyId).Status);
        Assert.Equal(401, Assert.Throws<ApiException>(() => scope.UserId).Status);
        Assert.Equal(401, Assert.Throws<ApiException>(() => scope.HasPermission("setup.write")).Status);
    }

    [Theory]
    [InlineData("tenant_id", null)]
    [InlineData("tenant_id", "not-a-guid")]
    [InlineData("tenant_id", "00000000-0000-0000-0000-000000000000")]
    [InlineData("company_id", null)]
    [InlineData("company_id", "not-a-guid")]
    [InlineData("company_id", "00000000-0000-0000-0000-000000000000")]
    [InlineData("user_id", null)]
    [InlineData("user_id", "not-a-guid")]
    [InlineData("user_id", "00000000-0000-0000-0000-000000000000")]
    public void MissingMalformedOrEmptyScopeClaimsFailClosed(string claim, string? value)
    {
        var context = ScopedContext();
        var identity = (ClaimsIdentity)context.User.Identity!;
        identity.RemoveClaim(identity.FindFirst(claim)!);
        if (value is not null) identity.AddClaim(new Claim(claim, value));
        var scope = Scope(context);
        var error = Assert.Throws<ApiException>(() =>
        {
            _ = claim switch { "tenant_id" => scope.TenantId, "company_id" => scope.CompanyId, _ => scope.UserId };
        });
        Assert.Equal(403, error.Status);
        Assert.Equal("MissingScopeClaim", error.Code);
    }

    [Fact]
    public void PermissionsAreExactCaseSensitiveServerClaimsAndTrackedForReplay()
    {
        var context = ScopedContext();
        context.Request.Headers["X-Permissions"] = "*";
        var scope = Scope(context);
        Assert.True(scope.HasPermission("setup.read"));
        Assert.False(scope.HasPermission("Setup.Read"));
        Assert.False(scope.HasPermission("setup.write"));
        Assert.False(scope.HasPermission("setup"));
        Assert.Equal(403, Assert.Throws<ApiException>(() => Api.RequirePermission(scope, "setup.write")).Status);
        var required = Assert.IsType<HashSet<string>>(context.Items["SetupRequiredPermissions"]);
        Assert.Contains("setup.read", required);
        Assert.Contains("setup.write", required);
        Assert.Contains("Setup.Read", required);
    }

    [Fact]
    public void ExplicitServerWildcardPermissionGrantsAccess()
    {
        var context = ScopedContext();
        ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim("permission", "*"));
        Assert.True(Scope(context).HasPermission("setup.write"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task DevelopmentKeyUsesOnlyServerConfiguredScopeAndPermissions(string environment)
    {
        using var provider = Services(environment).BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers["X-Api-Key"] = DevelopmentKey;
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        context.Request.Headers["X-Company-Id"] = Guid.NewGuid().ToString();
        context.Request.Headers["X-Permissions"] = "*";
        var result = await context.AuthenticateAsync("Setup");
        Assert.True(result.Succeeded, result.Failure?.Message);
        context.User = result.Principal!;
        var scope = Scope(context);
        Assert.Equal(Tenant, scope.TenantId);
        Assert.Equal(Company, scope.CompanyId);
        Assert.Equal(User, scope.UserId);
        Assert.True(scope.HasPermission("setup.read"));
        Assert.False(scope.HasPermission("setup.write"));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Test")] // Only the exact Testing environment is allowed.
    public async Task DevelopmentCredentialsCannotAuthenticateOutsideDevelopmentOrTesting(string environment)
    {
        using var provider = Services(environment).BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers["X-Api-Key"] = DevelopmentKey;
        Assert.False((await context.AuthenticateAsync("DevelopmentApiKey")).Succeeded);
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
        var selector = provider.GetRequiredService<IOptionsMonitor<PolicySchemeOptions>>().Get("Setup").ForwardDefaultSelector!;
        Assert.Equal(JwtBearerDefaults.AuthenticationScheme, selector(context));
    }

    [Theory]
    [InlineData("wrong-key")]
    [InlineData("")]
    [InlineData(" ")]
    public async Task InvalidDevelopmentKeysFailClosed(string key)
    {
        using var provider = Services("Testing").BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers["X-Api-Key"] = key;
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
    }

    [Fact]
    public async Task MultipleDevelopmentKeyHeadersDoNotAuthenticate()
    {
        using var provider = Services("Testing").BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers["X-Api-Key"] = new Microsoft.Extensions.Primitives.StringValues([DevelopmentKey, DevelopmentKey]);
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
    }

    [Theory]
    [InlineData("TenantId")]
    [InlineData("CompanyId")]
    [InlineData("UserId")]
    public async Task InvalidServerConfiguredScopeCannotAuthenticate(string field)
    {
        var overrides = new Dictionary<string, string?> { [$"Authentication:DevelopmentIdentities:0:{field}"] = Guid.Empty.ToString() };
        using var provider = Services("Testing", overrides).BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers["X-Api-Key"] = DevelopmentKey;
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
    }

    [Fact]
    public async Task ProductionJwtValidatesSignatureIssuerAudienceLifetimeAndRetainsScopedClaims()
    {
        using var provider = Services("Production").BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + Token();
        var result = await context.AuthenticateAsync("Setup");
        Assert.True(result.Succeeded, result.Failure?.Message);
        context.User = result.Principal!;
        Assert.Equal(Tenant, Scope(context).TenantId);
        Assert.Equal(Company, Scope(context).CompanyId);
        Assert.Equal(User, Scope(context).UserId);
        Assert.True(Scope(context).HasPermission("setup.read"));
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("expired")]
    public async Task ProductionJwtRejectsInvalidTrustOrLifetime(string invalid)
    {
        using var provider = Services("Production").BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + Token(
            issuer: invalid == "issuer" ? "foreign-issuer" : "test-issuer",
            audience: invalid == "audience" ? "foreign-audience" : "test-audience",
            signingKey: invalid == "signature" ? SigningKey + "-foreign" : SigningKey,
            expired: invalid == "expired");
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
    }

    [Fact]
    public async Task MissingTrustedJwtConfigurationFailsClosedEvenForOtherwiseValidToken()
    {
        using var provider = Services("Production", new Dictionary<string, string?> { ["Authentication:SigningKey"] = null }).BuildServiceProvider();
        using var lifetime = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = lifetime.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + Token();
        Assert.False((await context.AuthenticateAsync("Setup")).Succeeded);
    }

    [Fact]
    public void DefaultAuthorizationPolicyRequiresAuthenticationAndJwtMetadataIsHttpsOutsideTesting()
    {
        using var provider = Services("Production").BuildServiceProvider();
        var authorization = provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        Assert.NotNull(authorization.FallbackPolicy);
        Assert.Contains(authorization.FallbackPolicy.Requirements, requirement =>
            requirement is Microsoft.AspNetCore.Authorization.Infrastructure.DenyAnonymousAuthorizationRequirement);
        var bearer = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        Assert.True(bearer.RequireHttpsMetadata);
        Assert.False(bearer.MapInboundClaims);
        Assert.True(bearer.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.True(bearer.TokenValidationParameters.ValidateIssuer);
        Assert.True(bearer.TokenValidationParameters.ValidateAudience);
        Assert.True(bearer.TokenValidationParameters.ValidateLifetime);
    }

    [Fact]
    public async Task IdempotentReplayRechecksOriginalCommandPermissionBeforeRevealingReceipt()
    {
        var context = ScopedContext();
        using var response = new MemoryStream();
        context.Response.Body = response;
        using var provider = new ServiceCollection().AddSingleton<IRequestScope>(Scope(context)).BuildServiceProvider();
        context.RequestServices = provider;
        var receipt = new SetupRequestReceipt
        {
            RequestHash = "original", ResponseBody = "sensitive", RequiredPermissionsJson = "[\"setup.write\"]", StatusCode = 201
        };
        var error = await Assert.ThrowsAsync<ApiException>(() => Replay(context, receipt, "different"));
        Assert.Equal(403, error.Status); // Authorization takes precedence even over content-conflict disclosure.
        Assert.Empty(response.ToArray());
        Assert.False(context.Response.Headers.ContainsKey("Idempotent-Replay"));
    }

    [Fact]
    public async Task AuthorizedIdempotentReplayPreservesResultAndConcurrencyMetadata()
    {
        var context = ScopedContext();
        using var response = new MemoryStream();
        context.Response.Body = response;
        using var provider = new ServiceCollection().AddSingleton<IRequestScope>(Scope(context)).BuildServiceProvider();
        context.RequestServices = provider;
        var receipt = new SetupRequestReceipt
        {
            RequestHash = "same", ResponseBody = "{\"id\":\"saved\"}", RequiredPermissionsJson = "[\"setup.read\"]",
            StatusCode = 201, ContentType = "application/json", Etag = "\"7\"", Location = "/api/v1/saved"
        };
        await Replay(context, receipt, "same");
        Assert.Equal(201, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
        Assert.Equal("true", context.Response.Headers["Idempotent-Replay"].ToString());
        Assert.Equal("\"7\"", context.Response.Headers.ETag.ToString());
        Assert.Equal("/api/v1/saved", context.Response.Headers.Location.ToString());
        Assert.Equal(receipt.ResponseBody, Encoding.UTF8.GetString(response.ToArray()));
    }

    [Fact]
    public async Task AuthorizedReplayWithDifferentRequestContentIsConflictWithoutSavedBody()
    {
        var context = ScopedContext();
        using var response = new MemoryStream();
        context.Response.Body = response;
        using var provider = new ServiceCollection().AddSingleton<IRequestScope>(Scope(context)).BuildServiceProvider();
        context.RequestServices = provider;
        var receipt = new SetupRequestReceipt { RequestHash = "original", ResponseBody = "secret", RequiredPermissionsJson = "[\"setup.read\"]" };
        var error = await Assert.ThrowsAsync<ApiException>(() => Replay(context, receipt, "different"));
        Assert.Equal(409, error.Status);
        Assert.Equal("IdempotencyKeyConflict", error.Code);
        Assert.Empty(response.ToArray());
    }

    [Fact]
    public async Task ChangedIfMatchChangesRequestHashAndCannotReplayOldPreconditionResult()
    {
        var context = ScopedContext();
        context.Request.ContentType = "application/json";
        context.Request.QueryString = new QueryString("?mode=save");
        context.Request.Headers.IfMatch = "\"1\"";
        var body = Encoding.UTF8.GetBytes("{\"code\":\"A\"}");
        var original = RequestHash(context.Request, body);
        Assert.Equal(original, RequestHash(context.Request, body));
        context.Request.Headers.IfMatch = "\"2\"";
        var changed = RequestHash(context.Request, body);
        Assert.NotEqual(original, changed);
        using var response = new MemoryStream();
        context.Response.Body = response;
        using var provider = new ServiceCollection().AddSingleton<IRequestScope>(Scope(context)).BuildServiceProvider();
        context.RequestServices = provider;
        var receipt = new SetupRequestReceipt { RequestHash = original, ResponseBody = "saved", RequiredPermissionsJson = "[\"setup.read\"]" };
        var error = await Assert.ThrowsAsync<ApiException>(() => Replay(context, receipt, changed));
        Assert.Equal(409, error.Status);
        Assert.Empty(response.ToArray());
    }

    [Fact]
    public void RequestFingerprintIncludesQueryContentTypeAndBodyWithoutDelimiterCollisions()
    {
        var context = ScopedContext();
        context.Request.ContentType = "application/json";
        context.Request.QueryString = new QueryString("?x=a:b");
        context.Request.Headers.IfMatch = "\"1\"";
        var body = Encoding.UTF8.GetBytes("{}");
        var original = RequestHash(context.Request, body);
        Assert.NotEqual(original, RequestHash(context.Request, Encoding.UTF8.GetBytes("[]")));
        context.Request.ContentType = "text/plain";
        Assert.NotEqual(original, RequestHash(context.Request, body));
        context.Request.ContentType = "application/json";
        context.Request.QueryString = new QueryString("?x=a");
        Assert.NotEqual(original, RequestHash(context.Request, body));
        // Different structured fields cannot collide by relocating a colon between query and content type.
        context.Request.QueryString = new QueryString("?x=a:b");
        context.Request.ContentType = "c";
        var first = RequestHash(context.Request, body);
        context.Request.QueryString = new QueryString("?x=a");
        context.Request.ContentType = "b:c";
        Assert.NotEqual(first, RequestHash(context.Request, body));
        context.Request.Headers.IfMatch = "";
        var missingPrecondition = RequestHash(context.Request, body);
        context.Request.Headers.IfMatch = "\"1\"";
        Assert.NotEqual(missingPrecondition, RequestHash(context.Request, body));
    }

    private static string RequestHash(HttpRequest request, byte[] body) =>
        (string)typeof(SetupWriteMiddleware).GetMethod("ComputeRequestHash", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [request, body])!;

    // Exercise the replay guard directly, so authentication regressions never open a database or start the host.
    private static Task Replay(HttpContext context, SetupRequestReceipt receipt, string requestHash) =>
        (Task)typeof(SetupWriteMiddleware).GetMethod("Replay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [context, receipt, requestHash])!;

    private static ClaimRequestScope Scope(HttpContext context) => new(new HttpContextAccessor { HttpContext = context });
    private static HttpContext ScopedContext(bool authenticated = true) => new DefaultHttpContext
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("tenant_id", Tenant.ToString()), new Claim("company_id", Company.ToString()),
            new Claim("user_id", User.ToString()), new Claim("permission", "setup.read")], authenticated ? "test" : null))
    };

    private static ServiceCollection Services(string environment, Dictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:DevelopmentIdentities:0:ApiKey"] = DevelopmentKey,
            ["Authentication:DevelopmentIdentities:0:TenantId"] = Tenant.ToString(),
            ["Authentication:DevelopmentIdentities:0:CompanyId"] = Company.ToString(),
            ["Authentication:DevelopmentIdentities:0:UserId"] = User.ToString(),
            ["Authentication:DevelopmentIdentities:0:Permissions:0"] = "setup.read",
            ["Authentication:SigningKey"] = SigningKey,
            ["Authentication:Issuer"] = "test-issuer", ["Authentication:Audience"] = "test-audience"
        };
        if (overrides is not null) foreach (var (key, value) in overrides) settings[key] = value;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var hostEnvironment = new TestEnvironment { EnvironmentName = environment };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHostEnvironment>(hostEnvironment);
        services.AddHttpContextAccessor();
        services.AddSetupAuthentication(configuration, hostEnvironment);
        return services;
    }

    private static string Token(string issuer = "test-issuer", string audience = "test-audience", string signingKey = SigningKey, bool expired = false)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(issuer, audience, [
            new Claim("tenant_id", Tenant.ToString()), new Claim("company_id", Company.ToString()),
            new Claim("user_id", User.ToString()), new Claim("permission", "setup.read")],
            notBefore: now.AddMinutes(-10), expires: expired ? now.AddMinutes(-5) : now.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = nameof(AuthenticationTests);
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
