using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Enterprise.Api;

internal static class WorkItemAuthentication
{
    internal const string Read = "WorkItems.Read";
    internal const string Write = "WorkItems.Write";
    private const string RoleClaim = "roles";
    private const string Reader = "Reader";
    private const string Operator = "Operator";

    internal static void AddWorkItemAuthentication(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Authentication");
        var mode = settings["Mode"] ?? "Oidc";
        var issuer = Required(settings, "Issuer");
        var audience = Required(settings, "Audience");

        SymmetricSecurityKey? localKey = null;
        string? authority = null;
        switch (mode)
        {
            case "Oidc":
                authority = RequireHttpsUri(Required(settings, "Authority"), "Authority");
                RequireHttpsUri(issuer, "Issuer");
                break;
            case "LocalDemo" when builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"):
                localKey = LoadLocalKey(Required(settings, "SigningKey"));
                break;
            case "LocalDemo":
                throw new InvalidOperationException("LocalDemo JWTs are only accepted in Development or Testing.");
            default:
                throw new InvalidOperationException("Authentication:Mode must be Oidc or LocalDemo.");
        }

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.RequireHttpsMetadata = true;
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = issuer,
                    IssuerValidator = (candidate, _, _) => string.Equals(candidate, issuer, StringComparison.Ordinal)
                        ? candidate
                        : throw new SecurityTokenInvalidIssuerException("Unexpected token issuer."),
                    ValidAudience = audience,
                    IssuerSigningKey = localKey,
                    ValidAlgorithms = [localKey is null ? SecurityAlgorithms.RsaSha256 : SecurityAlgorithms.HmacSha256],
                    ValidTypes = [localKey is null ? "at+jwt" : "JWT"],
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    RequireAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    IgnoreTrailingSlashWhenValidatingAudience = false,
                    ClockSkew = TimeSpan.FromSeconds(15),
                    NameClaimType = "sub",
                    RoleClaimType = RoleClaim
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        var subjects = context.Principal?.FindAll("sub").ToArray() ?? [];
                        if (subjects.Length != 1 || string.IsNullOrWhiteSpace(subjects[0].Value))
                            context.Fail("A single non-empty subject is required.");

                        return Task.CompletedTask;
                    }
                };
            });

        builder.Services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            options.AddPolicy(Read, policy => policy.RequireAuthenticatedUser().RequireRole(Reader, Operator));
            options.AddPolicy(Write, policy => policy.RequireAuthenticatedUser().RequireRole(Operator));
        });
    }

    private static string Required(IConfigurationSection section, string name)
    {
        var value = section[name];
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Authentication:{name} is required.")
            : value;
    }

    private static string RequireHttpsUri(string value, string field)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException($"Authentication:{field} must be an HTTPS URL without credentials, query or fragment.");

        return value;
    }

    private static SymmetricSecurityKey LoadLocalKey(string value)
    {
        byte[] key;
        try
        {
            key = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Authentication:SigningKey must be a base64-encoded random key.");
        }

        if (key.Length < 32)
            throw new InvalidOperationException("Authentication:SigningKey must decode to at least 32 bytes.");

        return new SymmetricSecurityKey(key);
    }
}
