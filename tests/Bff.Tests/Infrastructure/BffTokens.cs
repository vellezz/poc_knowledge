using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.IdentityModel.Tokens;

namespace Bff.Tests.Infrastructure;

/// <summary>
/// Tokeny użytkownika dla testów BFF-ów: ten sam wystawca i klucz testowy (HS256) co testy serwisu
/// (<see cref="TestIdentity"/>), ale z listą odbiorców. Token z CIAM, który BFF przekazuje bez zmian, musi być ważny
/// i dla BFF-a (jego własny odbiorca), i dla serwisu (<see cref="TestIdentity.Audience"/>).
/// </summary>
public static class BffTokens
{
    public const string MentalAudience = "mental-bff";
    public const string FizjoAudience = "fizjo-bff";

    /// <summary>Odbiorcy domyślnego tokenu testów BFF: oba BFF-y experience i serwis.</summary>
    public static readonly string[] AllAudiences = [MentalAudience, FizjoAudience, TestIdentity.Audience];

    public static string Create(IEnumerable<Claim> claims, params string[] audiences) => Create(claims, DateTime.UtcNow.AddHours(1), audiences);

    /// <summary>Token ważny do <paramref name="expires"/> (UTC); w przeszłości — token przeterminowany.</summary>
    public static string Create(IEnumerable<Claim> claims, DateTime expires, params string[] audiences)
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestIdentity.SigningKey)), SecurityAlgorithms.HmacSha256);
        var all = claims.Concat(audiences.Select(a => new Claim(JwtRegisteredClaimNames.Aud, a)));
        var token = new JwtSecurityToken(TestIdentity.Issuer, audience: null, all,
            notBefore: expires.AddHours(-2), expires: expires, signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Token tożsamości testowej serwisu (claimy <c>sub</c>, <c>scope</c>) dla podanych odbiorców (domyślnie wszystkich).</summary>
    public static string For(TestIdentity identity, params string[] audiences)
        => Create(identity.Claims, audiences.Length == 0 ? AllAudiences : audiences);
}
