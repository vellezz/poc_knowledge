using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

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
    public IActionResult Issue([FromQuery] string? sub, [FromQuery] string? scope)
    {
        if (auth.Value.SigningKey is not { Length: > 0 } signingKey) return NotFound();

        var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = auth.Value.Authority,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = string.IsNullOrWhiteSpace(sub) ? TestUser : sub,
                ["scope"] = string.IsNullOrWhiteSpace(scope) ? devToken.Value.Scopes : scope,
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        };
        foreach (var audience in auth.Value.Audiences.Concat(devToken.Value.Audiences).Distinct(StringComparer.Ordinal))
        {
            descriptor.Audiences.Add(audience);
        }

        return Ok(new DevToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt));
    }
}
