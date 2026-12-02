using System.Text;
using Bff.Common.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Bff.Common.Authentication;

public static class BffAuthentication
{
    public const string TestingEnvironment = "Testing";

    public static IServiceCollection AddBffAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        var jwt = services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration, IHostEnvironment>((options, config, environment) =>
            {
                var authority = config["Auth:Authority"] is { Length: > 0 } value
                    ? value
                    : throw new InvalidOperationException("Brak wymaganej konfiguracji 'Auth:Authority'.");
                var audiences = config.GetSection("Auth:Audiences").Get<string[]>() is { Length: > 0 } list
                    ? list
                    : throw new InvalidOperationException("Brak wymaganej konfiguracji 'Auth:Audiences'.");

                options.MapInboundClaims = false; // claimy zachowują krótkie nazwy (sub, scope)
                var parameters = new TokenValidationParameters
                {
                    ValidAudiences = audiences,
                    NameClaimType = "sub",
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
                    options.Authority = authority;
                }

                options.TokenValidationParameters = parameters;
            });
        if (!BuildTimeDocumentGeneration.IsRunning)
            jwt.ValidateOnStart();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
