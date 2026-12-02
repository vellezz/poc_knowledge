using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Admin.Bff.Tests.Infrastructure;

public static class TestTokens
{
    public const string Issuer = "https://ciam.test";
    public const string SigningKey = "bff-tests-signing-key-with-at-least-32-bytes";
    public const string BffAudience = "admin-bff";
    public const string ServiceAudience = "materials-api";

    public static string For(params string[] audiences)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256);
        string[] aud = audiences.Length == 0 ? [BffAudience, ServiceAudience] : audiences;
        Claim[] claims = [new("sub", "editor-1"), new("scope", "materials.content.read materials.content.write"), .. aud.Select(a => new Claim("aud", a))];
        var expires = DateTime.UtcNow.AddHours(1);
        var token = new JwtSecurityToken(Issuer, audience: null, claims, notBefore: expires.AddHours(-2), expires: expires, signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
