using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Tests.Fakes;

/// <summary>Użytkownik testu: <c>sub</c> i zakresy ustawiane wprost.</summary>
internal sealed class FakeCurrentUser : ICurrentUser
{
    public bool IsAuthenticated { get; set; } = true;

    public string? Subject { get; set; } = "redaktor-1";

    public HashSet<string> Scopes { get; } = [];

    public bool HasScope(string scope) => Scopes.Contains(scope);
}
