namespace Materials.Shared.Auth;

/// <summary>Claimy tokenu użytkownika, które serwis czyta (krótkie nazwy JWT, bez mapowania).</summary>
public static class JwtClaims
{
    /// <summary>Identyfikator użytkownika — jedyne źródło tożsamości.</summary>
    public const string Subject = "sub";

    /// <summary>Zakresy rozdzielone spacją.</summary>
    public const string Scope = "scope";
}
