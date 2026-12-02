using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Workflow;

namespace Materials.Application.Editorial;

/// <summary>
/// Bieżący użytkownik jako wykonawca operacji redakcyjnej — jedyne miejsce, które tłumaczy zakresy tokenu na uprawnienia
/// redakcyjne: <c>materials.content.write</c> → zapis i wysłanie do recenzji, <c>materials.content.review</c> →
/// zatwierdzenie i odrzucenie, <c>materials.content.publish</c> → publikacja, cofnięcie do szkicu i wycofanie,
/// <c>materials.content.delete</c> → usunięcie materiału albo kursu. Czy uprawnienie wystarcza, rozstrzyga agregat.
/// </summary>
public static class CurrentEditor
{
    public static EditorialActor AsEditor(this ICurrentUser user)
        => new(user.Subject ?? string.Empty, PermissionsOf(user));

    private static IEnumerable<EditorialPermission> PermissionsOf(ICurrentUser user)
    {
        if (user.HasScope(MaterialsScopes.ContentWrite)) yield return EditorialPermission.Write;
        if (user.HasScope(MaterialsScopes.ContentReview)) yield return EditorialPermission.Review;
        if (user.HasScope(MaterialsScopes.ContentPublish)) yield return EditorialPermission.Publish;
        if (user.HasScope(MaterialsScopes.ContentDelete)) yield return EditorialPermission.Delete;
    }
}
