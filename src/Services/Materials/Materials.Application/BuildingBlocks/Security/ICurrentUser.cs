namespace Materials.Application.BuildingBlocks.Security;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string? Subject { get; }

    bool HasScope(string scope);
}
