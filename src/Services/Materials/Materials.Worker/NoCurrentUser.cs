using Materials.Application.BuildingBlocks.Security;

namespace Materials.Worker;

internal sealed class NoCurrentUser : ICurrentUser
{
    public string? Subject => null;

    public bool HasScope(string scope) => false;
}
