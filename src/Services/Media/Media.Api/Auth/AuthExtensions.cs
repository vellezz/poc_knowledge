using System.Text;
using Media.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Media.Api.Auth;

public static class AuthExtensions
{
    public const string TestingEnvironment = "Testing";

    public static IServiceCollection AddMediaAuth(this IServiceCollection services)
    {
        services.AddOptions<AuthOptions>().BindConfiguration(AuthOptions.Section)
            .ValidateDataAnnotations()
            .Validate<IHostEnvironment>(
                (auth, environment) => auth.SigningKey is not { Length: > 0 } || environment.IsDevelopment() || environment.IsEnvironment(TestingEnvironment),
                $"Auth:SigningKey (klucz testowy) jest dozwolony tylko w środowisku Development albo {TestingEnvironment}.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((options, configured) =>
            {
                var auth = configured.Value;
                options.MapInboundClaims = false; // claimy zachowują krótkie nazwy (sub, scope)
                var parameters = new TokenValidationParameters
                {
                    ValidAudiences = auth.Audiences,
                    NameClaimType = JwtClaims.Subject,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                };

                if (auth.SigningKey is { Length: > 0 } signingKey)
                {
                    parameters.ValidIssuer = auth.Authority;
                    parameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
                    parameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
                }
                else
                {
                    options.Authority = auth.Authority; // wystawca i klucze podpisu z metadanych OIDC
                }

                options.TokenValidationParameters = parameters;
            })
            .ValidateOnStart(); // built at start, and with it AuthOptions is read and validated

        var authorization = services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        foreach (var scope in MediaScopes.All)
        {
            authorization.AddPolicy(scope, policy => policy.RequireAuthenticatedUser().RequireAssertion(context => context.User.HasScope(scope)));
        }

        return services;
    }
}
