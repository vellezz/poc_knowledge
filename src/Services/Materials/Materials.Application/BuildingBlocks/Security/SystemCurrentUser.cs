namespace Materials.Application.BuildingBlocks.Security;

public sealed class SystemCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => true;

    public string? Subject => null;

    public bool HasScope(string scope) => true;
}
