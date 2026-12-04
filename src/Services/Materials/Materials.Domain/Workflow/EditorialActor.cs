namespace Materials.Domain.Workflow;

public sealed class EditorialActor(string userId, IEnumerable<EditorialPermission> permissions)
{
    private readonly HashSet<EditorialPermission> _permissions = [.. permissions];

    public string UserId { get; } = userId;

    public IReadOnlyCollection<EditorialPermission> Permissions => _permissions;

    public bool Can(EditorialPermission permission) => _permissions.Contains(permission);
}
