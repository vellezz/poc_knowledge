namespace Materials.Application.BuildingBlocks.Security;

public interface ICurrentUser
{
    string? Subject { get; }

    bool HasScope(string scope);
}
