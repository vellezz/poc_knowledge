using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeCurrentUser : ICurrentUser
{
    public string? Subject { get; set; } = "redaktor-1";

    public HashSet<string> Scopes { get; } = [];

    public bool HasScope(string scope) => Scopes.Contains(scope);
}
