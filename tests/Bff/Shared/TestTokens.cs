using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Bff.Tests;

public static class TestTokens
{
    public const string Issuer = "https://ciam.test";
    public const string SigningKey = "bff-tests-signing-key-with-at-least-32-bytes";
    public const string ServiceAudience = "materials-api";
    private const string Scopes = "materials.catalog.read materials.activity materials.content.read materials.content.write";

    public static string BffAudience => Repository.BffProject.Replace('.', '-').ToLowerInvariant();

    public static string For(string subject = "user-1", params string[] audiences)
        => Create(subject, DateTime.UtcNow.AddHours(1), SigningKey, audiences.Length == 0 ? [BffAudience, ServiceAudience] : audiences);

    public static string Create(string subject, DateTime expires, string signingKey, params string[] audiences)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
        Claim[] claims = [new("sub", subject), new("scope", Scopes), .. audiences.Select(a => new Claim("aud", a))];
        var token = new JwtSecurityToken(Issuer, audience: null, claims, notBefore: expires.AddHours(-2), expires: expires, signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
