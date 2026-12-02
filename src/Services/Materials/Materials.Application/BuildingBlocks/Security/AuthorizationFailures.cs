using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Security;

public static class AuthorizationFailures
{
    public static readonly Failure Unauthenticated = Failure.Forbidden("Operacja wymaga uwierzytelnionego użytkownika.");

    public static readonly Failure UserRequired =
        Failure.Unauthorized("Dane użytkownika wymagają tokenu z identyfikatorem użytkownika (sub, do 64 znaków).");

    public static Failure MissingScope(string scope) => Failure.Forbidden($"Brak wymaganego zakresu '{scope}'.");
}
