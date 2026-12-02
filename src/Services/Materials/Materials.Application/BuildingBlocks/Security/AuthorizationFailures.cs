using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Porażki autoryzacji: potoku (403 <c>forbidden</c>, ten sam kod co odmowa polityki endpointu) i handlera, który potrzebuje
/// użytkownika żądania (401 <c>unauthorized</c>).
/// </summary>
public static class AuthorizationFailures
{
    public static readonly Failure Unauthenticated = Failure.Forbidden("Operacja wymaga uwierzytelnionego użytkownika.");

    /// <summary>Dane „moje” bez użytkownika: token bez <c>sub</c> (albo z dłuższym niż 64 znaki) nie wskazuje właściciela.</summary>
    public static readonly Failure UserRequired =
        Failure.Unauthorized("Dane użytkownika wymagają tokenu z identyfikatorem użytkownika (sub, do 64 znaków).");

    public static Failure MissingScope(string scope) => Failure.Forbidden($"Brak wymaganego zakresu '{scope}'.");
}
