using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Materials.Api.Auth;
using Microsoft.IdentityModel.Tokens;

namespace Materials.IntegrationTests.Infrastructure;

public sealed record TestIdentity(IReadOnlyList<Claim> Claims, string? Language = null, string? Experience = null)
{
    public const string Issuer = "materials-tests";
    public const string Audience = "materials-api";
    public const string SigningKey = "materials-tests-signing-key-long-enough-for-hs512-0123456789abcd";

    public static readonly string[] ReaderScopes = [Scopes.CatalogRead, Scopes.Activity];

    public static TestIdentity Reader(string userId, string experience, string language)
        => new([new("sub", userId), ScopeClaim(ReaderScopes)], language, experience);

    public static TestIdentity ReaderWith(string? experience, string? language, string userId = "czytelnik-1")
        => new([new("sub", userId), ScopeClaim(ReaderScopes)], language, experience);

    public static TestIdentity Admin(string role, string userId = "panel-1")
        => Scoped(userId, RoleScopes(role));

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
