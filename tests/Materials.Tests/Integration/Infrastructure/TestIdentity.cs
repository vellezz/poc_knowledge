using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Materials.Shared.Auth;
using Microsoft.IdentityModel.Tokens;

namespace Materials.Tests.Integration.Infrastructure;

/// <summary>
/// Tożsamość testowa: claimy tokenu użytkownika (<c>sub</c>, <c>scope</c>) oraz experience i język, które klient testowy
/// dopisuje do żądań czytelnika jako parametry (<see cref="ReaderParametersHandler"/>), tak jak zrobi to BFF.
/// </summary>
public sealed record TestIdentity(IReadOnlyList<Claim> Claims, string? Language = null, string? Experience = null)
{
    public const string Issuer = "materials-tests";
    public const string Audience = "materials-api";
    // 64 bajty: wystarcza także do HS512, którym test sprawdza, że przyjmowany jest wyłącznie HS256.
    public const string SigningKey = "materials-tests-signing-key-long-enough-for-hs512-0123456789abcd";

    /// <summary>Zakresy czytelnika: katalog i własna aktywność.</summary>
    public static readonly string[] ReaderScopes = [Scopes.CatalogRead, Scopes.Activity];

    public static TestIdentity Reader(string userId, string experience, string language)
        => new([new("sub", userId), ScopeClaim(ReaderScopes)], language, experience);

    /// <summary>Token czytelnika z <c>sub</c> i zakresami czytelnika, z podanymi (albo brakującymi) parametrami żądania.</summary>
    public static TestIdentity ReaderWith(string? experience, string? language, string userId = "czytelnik-1")
        => new([new("sub", userId), ScopeClaim(ReaderScopes)], language, experience);

    /// <summary>
    /// Dawna rola panelu przełożona na zestaw zakresów (plan, „Granica BFF ↔ serwis”): autor = content.read +
    /// content.write; recenzent = content.read + content.review; redaktor = autor + content.publish +
    /// dictionaries.write; operator = redaktor + content.review + content.delete + search.reindex (decyzja R4b). Inna nazwa nie daje zakresów.
    /// </summary>
    public static TestIdentity Admin(string role, string userId = "panel-1")
        => Scoped(userId, RoleScopes(role));

    /// <summary>Token użytkownika z dokładnie tymi zakresami.</summary>
    public static TestIdentity Scoped(string userId, params string[] scopes)
        => new([new("sub", userId), ScopeClaim(scopes)]);

    public static string[] RoleScopes(string role)
    {
        string[] author = [Scopes.ContentRead, Scopes.ContentWrite];
        string[] editor = [.. author, Scopes.ContentPublish, Scopes.DictionariesWrite];
        return role switch
        {
            "author" => author,
            "reviewer" => [Scopes.ContentRead, Scopes.ContentReview],
            "editor" => editor,
            "operator" => [.. editor, Scopes.ContentReview, Scopes.ContentDelete, Scopes.SearchReindex],
            _ => [],
        };
    }

    public static Claim ScopeClaim(params string[] scopes) => new("scope", string.Join(' ', scopes));

    public string CreateToken()
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Issuer, Audience, Claims,
            expires: DateTime.UtcNow.AddHours(1), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
