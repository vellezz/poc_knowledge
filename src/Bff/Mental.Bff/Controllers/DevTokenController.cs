using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace Mental.Bff.Controllers;

// A token for the test environment while there is no CIAM: signed with the test key (Auth:SigningKey, which the host accepts
// only in Development and Testing) for this BFF and the services behind it. Without the key the endpoint answers 404.
[ApiController]
[AllowAnonymous]
[Route("dev/token")]
public sealed class DevTokenController(IOptions<AuthOptions> auth, IOptions<DevTokenOptions> devToken) : ControllerBase
{
    private const string TestUser = "test-user";

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public sealed record DevToken(string AccessToken, DateTimeOffset ExpiresAt);

    [HttpGet]
    [ProducesResponseType<DevToken>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Issue(
        [FromQuery] string? userType, [FromQuery] string? sub, [FromQuery] string[]? scope, [FromQuery] string[]? claim)
    {
        if (auth.Value.SigningKey is not { Length: > 0 } signingKey) return NotFound();
        var options = devToken.Value;
        var type = string.IsNullOrWhiteSpace(userType) ? options.DefaultUserType : userType;
        if (!options.UserTypes.TryGetValue(type, out var typeScope))
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: $"Nieznany typ użytkownika '{type}'.");

        var claims = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var item in claim ?? [])
        {
            var separator = item.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
                return Problem(statusCode: StatusCodes.Status400BadRequest, detail: $"Claim '{item}' musi mieć postać nazwa=wartość.");
            claims[item[..separator]] = item[(separator + 1)..];
        }

        claims["sub"] = string.IsNullOrWhiteSpace(sub) ? TestUser : sub;
        claims["scope"] = scope is { Length: > 0 } ? string.Join(' ', scope) : typeScope;
        var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = auth.Value.Authority,
            Expires = expiresAt.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        };
        foreach (var audience in auth.Value.Audiences.Concat(options.Audiences).Distinct(StringComparer.Ordinal))
        {
            descriptor.Audiences.Add(audience);
        }

        return Ok(new DevToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt));
    }

    // The choices of the parameters come from the configuration (DevToken), so Scalar offers them as lists.
    public static void Describe(OpenApiOperation operation, DevTokenOptions options)
    {
        operation.Summary = "Token testowy (bez CIAM) dla tego BFF-a i serwisów za nim";
        operation.Description = "Działa tylko z kluczem testowym (Auth:SigningKey) w środowisku Development albo Testing; bez klucza 404.";
        foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>())
        {
            if (parameter.Schema is not OpenApiSchema schema) continue;
            switch (parameter.Name)
            {
                case "userType":
                    parameter.Description = "Typ użytkownika; wyznacza zakresy tokenu.";
                    schema.Enum = [.. options.UserTypes.Keys.Order(StringComparer.Ordinal).Select(key => (JsonNode)JsonValue.Create(key))];
                    schema.Default = JsonValue.Create(options.DefaultUserType);
                    break;
                case "sub":
                    parameter.Description = "Identyfikator użytkownika (claim sub).";
                    schema.Default = JsonValue.Create(TestUser);
                    break;
                case "scope" when schema.Items is OpenApiSchema items:
                    parameter.Description = "Zakresy zamiast zakresów typu użytkownika.";
                    items.Enum = [.. options.Scopes.Select(value => (JsonNode)JsonValue.Create(value))];
                    break;
                case "claim":
                    parameter.Description = "Dodatkowy claim w postaci nazwa=wartość, np. name=Anna; można podać kilka.";
                    break;
            }
        }
    }
}
