using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Materials.Shared.Auth;

/// <summary>
/// Uwierzytelnienie tokenem użytkownika (JWT z CIAM, przekazanym przez BFF bez zmian) i autoryzacja po zakresach.
/// </summary>
public static class AuthExtensions
{
    /// <summary>
    /// Konfiguracja <c>Auth</c>: <c>Authority</c> (wystawca; klucze z jego metadanych OIDC) i <c>Audiences</c> (lista
    /// akceptowanych odbiorców). <c>Auth:SigningKey</c> — wyłącznie testy i praca lokalna — zastępuje metadane kluczem
    /// symetrycznym (tylko HS256), a wystawcą jest wtedy wartość <c>Authority</c>.
    /// </summary>
    public static IServiceCollection AddMaterialsAuth(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Opcje czytane leniwie, żeby konfiguracja nadpisana przez hosta testowego została uwzględniona.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((options, config) =>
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
                    parameters.ValidIssuer = authority;
                    parameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
                    // Tylko algorytm klucza testowego; inne (także "none") są odrzucane.
                    parameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
                }
                else
                {
                    options.Authority = authority; // wystawca i klucze podpisu z metadanych OIDC
                }

                options.TokenValidationParameters = parameters;
            });

        var authorization = services.AddAuthorizationBuilder()
            // Endpoint bez jawnej polityki jest zamknięty: wymaga uwierzytelnienia. Wyjątki (np. /health) są oznaczone AllowAnonymous.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // Jedna polityka na zakres, o nazwie zakresu. Zakresy redakcji wymagają też sub: działający użytkownik trafia do dziennika.
        foreach (var scope in Scopes.All)
        {
            authorization.AddPolicy(scope, policy =>
            {
                policy.RequireAuthenticatedUser().RequireAssertion(context => context.User.HasScope(scope));
                if (Scopes.Editorial.Contains(scope))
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
