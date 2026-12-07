using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Media.IntegrationTests.Infrastructure;

public static class TestIdentity
{
    public const string Issuer = "media-tests";
    public const string Audience = "media-api";
    public const string SigningKey = "media-tests-signing-key-long-enough-for-hs256-0123456789abcdef";

    public static string Token(params string[] scopes) => Token("redaktor-1", scopes);

    public static string Token(string subject, params string[] scopes)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256);
        Claim[] claims = [new("sub", subject), new("scope", string.Join(' ', scopes))];
        var token = new JwtSecurityToken(Issuer, Audience, claims, expires: DateTime.UtcNow.AddHours(1), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
