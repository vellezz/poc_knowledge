namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Użytkownik bieżącego żądania: czy jest uwierzytelniony, jego <c>sub</c> i zakresy tokenu. Jedyne źródło tożsamości
/// przypadków użycia — komendy nie niosą identyfikatora użytkownika ani uprawnień.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Claim <c>sub</c>; <c>null</c> dla tożsamości systemowej (praca w tle).</summary>
    string? Subject { get; }

    bool HasScope(string scope);
}
