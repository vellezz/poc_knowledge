namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Kto wykonuje operację redakcyjną: identyfikator użytkownika (do dziennika obiegu) i jego uprawnienia redakcyjne.
/// Jedyne miejsce, które odpowiada na pytanie „czy może”; brak uprawnienia to brak zgody.
/// </summary>
public sealed class EditorialActor(string userId, IEnumerable<EditorialPermission> permissions)
{
    private readonly HashSet<EditorialPermission> _permissions = [.. permissions];

    public string UserId { get; } = userId;

    /// <summary>Uprawnienia wykonawcy (bez powtórzeń).</summary>
    public IReadOnlyCollection<EditorialPermission> Permissions => _permissions;

    public bool Has(EditorialPermission permission) => _permissions.Contains(permission);
}
