using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Security;

/// <summary>Porażki autoryzacji potoku (403 <c>forbidden</c>, ten sam kod co odmowa polityki endpointu).</summary>
public static class AuthorizationFailures
{
    public static readonly Failure Unauthenticated = Failure.Forbidden("Operacja wymaga uwierzytelnionego użytkownika.");

    public static Failure MissingScope(string scope) => Failure.Forbidden($"Brak wymaganego zakresu '{scope}'.");
}
