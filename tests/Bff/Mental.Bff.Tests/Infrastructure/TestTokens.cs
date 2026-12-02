using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Mental.Bff.Tests.Infrastructure;

/// <summary>
/// Tokeny użytkownika dla testów BFF-a: wystawca i klucz testowy (HS256) z konfiguracji hosta testowego. Token z CIAM ma
/// w <c>aud</c> odbiorcę BFF-a i serwisu; BFF sprawdza tylko swojego, a serwis (tu: atrapa) — swojego.
/// </summary>
public static class TestTokens
{
    public const string Issuer = "https://ciam.test";
    public const string SigningKey = "bff-tests-signing-key-with-at-least-32-bytes";
    public const string BffAudience = "mental-bff";
    public const string ServiceAudience = "materials-api";

    /// <summary>Ważny token użytkownika <paramref name="subject"/> dla podanych odbiorców (domyślnie BFF-a i serwisu).</summary>
    public static string For(string subject = "user-1", params string[] audiences)
        => Create(subject, DateTime.UtcNow.AddHours(1), SigningKey, audiences.Length == 0 ? [BffAudience, ServiceAudience] : audiences);

    /// <summary>Token ważny do <paramref name="expires"/> (UTC), podpisany kluczem <paramref name="signingKey"/>.</summary>
    public static string Create(string subject, DateTime expires, string signingKey, params string[] audiences)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
        Claim[] claims = [new("sub", subject), new("scope", "materials.catalog.read materials.activity"), .. audiences.Select(a => new Claim("aud", a))];
        var token = new JwtSecurityToken(Issuer, audience: null, claims, notBefore: expires.AddHours(-2), expires: expires, signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
