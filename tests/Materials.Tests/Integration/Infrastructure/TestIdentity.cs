using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Materials.Tests.Integration.Infrastructure;

/// <summary>Tożsamość testowa: claimy tokenu JWT (D4) i opcjonalny język żądania.</summary>
public sealed record TestIdentity(IReadOnlyList<Claim> Claims, string? Language = null)
{
    public const string Issuer = "materials-tests";
    public const string Audience = "materials-api";
    // 64 bajty: wystarcza także do HS512, którym test sprawdza, że przyjmowany jest wyłącznie HS256.
    public const string SigningKey = "materials-tests-signing-key-long-enough-for-hs512-0123456789abcd";

    public static TestIdentity Reader(string userId, string experience, string language)
        => new([new("sub", userId), new("experience", experience)], language);

    public static TestIdentity Admin(string role, string userId = "panel-1")
        => new([new("sub", userId), new("role", role)]);

    public static TestIdentity Internal()
        => new([new("sub", "internal-1"), new("scope", "materials.internal")]);

    public string CreateToken()
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Issuer, Audience, Claims,
            expires: DateTime.UtcNow.AddHours(1), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
