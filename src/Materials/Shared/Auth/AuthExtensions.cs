using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Materials.Shared.Auth;

public static class AuthExtensions
{
    public static IServiceCollection AddMaterialsAuth(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Opcje czytane leniwie, żeby konfiguracja nadpisana przez hosta testowego została uwzględniona.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((options, config) =>
            {
                options.MapInboundClaims = false; // claimy zachowują krótkie nazwy (sub, role, scope)
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = Required(config, "Auth:Issuer"),
                    ValidAudience = Required(config, "Auth:Audience"),
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Required(config, "Auth:SigningKey"))),
                    NameClaimType = Policies.Claims.Subject,
                    RoleClaimType = Policies.Claims.Role,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    // Tylko algorytm, którym BFF podpisuje tokeny; inne (także "none") są odrzucane.
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                };
            });

        services.AddAuthorizationBuilder()
            // Endpoint bez jawnej polityki jest zamknięty: wymaga uwierzytelnienia. Wyjątki (np. /health) są oznaczone AllowAnonymous.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Reader, p => p.RequireAuthenticatedUser().RequireClaim(Policies.Claims.Experience))
            // Role kumulatywne (D5): operator może wszystko, editor to co autor, plus własne uprawnienia.
            // Każda polityka panelu wymaga też claimu sub: to identyfikator działającego użytkownika (dziennik obiegu).
            .AddPolicy(Policies.Author, p => Panel(p, Policies.Roles.Author, Policies.Roles.Editor, Policies.Roles.Operator))
            .AddPolicy(Policies.Reviewer, p => Panel(p, Policies.Roles.Reviewer, Policies.Roles.Operator))
            .AddPolicy(Policies.Editor, p => Panel(p, Policies.Roles.Editor, Policies.Roles.Operator))
            .AddPolicy(Policies.Operator, p => Panel(p, Policies.Roles.Operator))
            .AddPolicy(Policies.AdminRead, p => Panel(p,
                Policies.Roles.Author, Policies.Roles.Reviewer, Policies.Roles.Editor, Policies.Roles.Operator))
            .AddPolicy(Policies.Internal, p => p.RequireAuthenticatedUser().RequireAssertion(ctx =>
                ctx.User.FindAll(Policies.Claims.Scope)
                    .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .Contains(Policies.InternalScope)));

        return services;
    }

    private static void Panel(AuthorizationPolicyBuilder policy, params string[] roles)
        => policy.RequireClaim(Policies.Claims.Subject).RequireRole(roles);

    private static string Required(IConfiguration config, string key)
        => config[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Brak wymaganej konfiguracji '{key}'.");
}
