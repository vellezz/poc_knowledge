using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Workflow;

namespace Materials.Application.Editorial;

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
