using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

public sealed class ClaimRequestScope(IHttpContextAccessor accessor) : IRequestScope
{
    private ClaimsPrincipal User => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        ? user : throw new ApiException(401, "AuthenticationRequired", "An authenticated setup identity is required.");
    private Guid Claim(string name) => Guid.TryParse(User.FindFirstValue(name), out var value) && value != Guid.Empty
        ? value : throw new ApiException(403, "MissingScopeClaim", $"The authenticated identity requires a valid {name} claim.");
    public Guid TenantId => Claim("tenant_id");
    public Guid CompanyId => Claim("company_id");
    public Guid UserId => Claim("user_id");
    public bool HasPermission(string permission)
    {
        if (accessor.HttpContext is { } context)
        {
            if (context.Items["SetupRequiredPermissions"] is not HashSet<string> required)
                context.Items["SetupRequiredPermissions"] = required = new HashSet<string>(StringComparer.Ordinal);
            required.Add(permission);
        }
        return User.FindAll("permission").Any(x => x.Value == permission || x.Value == "*");
    }
}

public static class SetupAuthentication
{
    public static IServiceCollection AddSetupAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var local = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        services.AddAuthentication("Setup")
            .AddPolicyScheme("Setup", "Scoped ERP authentication", options => options.ForwardDefaultSelector = context =>
                local && context.Request.Headers.ContainsKey("X-Api-Key") ? "DevelopmentApiKey" : JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                var authority = configuration["Authentication:Authority"];
                options.Audience = configuration["Authentication:Audience"];
                options.RequireHttpsMetadata = !environment.IsEnvironment("Testing");
                if (!string.IsNullOrWhiteSpace(authority)) options.Authority = authority;
                else if (configuration["Authentication:SigningKey"] is { Length: >= 32 } signingKey)
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                        ValidateIssuer = true, ValidIssuer = configuration["Authentication:Issuer"],
                        ValidateAudience = true, ValidAudience = configuration["Authentication:Audience"],
                        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30)
                    };
                }
                // With no configured authority/key there is no trusted issuer, so protected APIs fail closed.
            })
            .AddScheme<AuthenticationSchemeOptions, DevelopmentApiKeyHandler>("DevelopmentApiKey", _ => { });
        services.AddAuthorization(options => options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().Build());
        services.AddScoped<IRequestScope, ClaimRequestScope>();
        return services;
    }
}

/// <summary>Development/test only. Identities/scopes/permissions are server configured, never accepted as caller headers.</summary>
public sealed class DevelopmentApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration, IHostEnvironment environment)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            return Task.FromResult(AuthenticateResult.Fail("Development credentials are disabled."));
        if (!Request.Headers.TryGetValue("X-Api-Key", out var values) || values.Count != 1)
            return Task.FromResult(AuthenticateResult.NoResult());
        var presented = values[0];
        if (string.IsNullOrWhiteSpace(presented) || presented.Length > 512)
            return Task.FromResult(AuthenticateResult.Fail("Invalid credentials."));
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(presented));
        foreach (var identity in configuration.GetSection("Authentication:DevelopmentIdentities").GetChildren())
        {
            var key = identity["ApiKey"];
            if (key is null || key.Length < 32 || !CryptographicOperations.FixedTimeEquals(digest, SHA256.HashData(Encoding.UTF8.GetBytes(key)))) continue;
            if (!Guid.TryParse(identity["TenantId"], out var tenant) || tenant == Guid.Empty ||
                !Guid.TryParse(identity["CompanyId"], out var company) || company == Guid.Empty ||
                !Guid.TryParse(identity["UserId"], out var user) || user == Guid.Empty)
                return Task.FromResult(AuthenticateResult.Fail("The server identity configuration is invalid."));
            var claims = new List<Claim> { new("tenant_id", tenant.ToString()), new("company_id", company.ToString()),
                new("user_id", user.ToString()), new(ClaimTypes.NameIdentifier, user.ToString()) };
            claims.AddRange(identity.GetSection("Permissions").GetChildren().Select(x => new Claim("permission", x.Value ?? "")));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
        return Task.FromResult(AuthenticateResult.Fail("Invalid credentials."));
    }
}
