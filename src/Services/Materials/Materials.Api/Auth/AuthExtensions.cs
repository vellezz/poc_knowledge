using System.Text;
using Materials.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Materials.Api.Auth;

public static class AuthExtensions
{
    public const string TestingEnvironment = "Testing";

    public static IServiceCollection AddMaterialsAuth(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        var jwt = services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration, IHostEnvironment>((options, config, environment) =>
            {
                var authority = Required(config, "Auth:Authority");
                var audiences = config.GetSection("Auth:Audiences").Get<string[]>() is { Length: > 0 } list
                    ? list
                    : throw new InvalidOperationException("Brak wymaganej konfiguracji 'Auth:Audiences'.");

                options.MapInboundClaims = false; // claimy zachowują krótkie nazwy (sub, scope)
                var parameters = new TokenValidationParameters
                {
                    ValidAudiences = audiences,
                    NameClaimType = JwtClaims.Subject,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                };

                if (config["Auth:SigningKey"] is { Length: > 0 } signingKey)
                {
                    if (!environment.IsDevelopment() && !environment.IsEnvironment(TestingEnvironment))
                    {
                        throw new InvalidOperationException(
                            $"Auth:SigningKey (klucz testowy) jest dozwolony tylko w środowisku Development albo {TestingEnvironment}, nie w {environment.EnvironmentName}.");
                    }

                    parameters.ValidIssuer = authority;
                    parameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
                    parameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
                }
                else
                {
                    options.Authority = authority; // wystawca i klucze podpisu z metadanych OIDC
                }

                options.TokenValidationParameters = parameters;
            });

        if (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
        {
            jwt.ValidateOnStart();
        }

        var authorization = services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        foreach (var scope in MaterialsScopes.All)
        {
            authorization.AddPolicy(scope, policy =>
            {
                policy.RequireAuthenticatedUser().RequireAssertion(context => context.User.HasScope(scope));
                if (MaterialsScopes.Editorial.Contains(scope))
                {
                    policy.RequireClaim(JwtClaims.Subject);
                }
            });
        }

        return services;
    }

    private static string Required(IConfiguration config, string key)
        => config[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Brak wymaganej konfiguracji '{key}'.");
}
