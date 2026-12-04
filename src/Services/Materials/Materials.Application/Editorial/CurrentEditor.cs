using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Workflow;

namespace Materials.Application.Editorial;

public static class CurrentEditor
{
    public static Result<EditorialActor> RequireEditor(this ICurrentUser user)
    {
        if (string.IsNullOrEmpty(user.Subject)) return AuthorizationFailures.EditorRequired;
        return new EditorialActor(user.Subject, PermissionsOf(user));
    }

    private static IEnumerable<EditorialPermission> PermissionsOf(ICurrentUser user)
    {
        if (user.HasScope(MaterialsScopes.ContentWrite)) yield return EditorialPermission.Write;
        if (user.HasScope(MaterialsScopes.ContentReview)) yield return EditorialPermission.Review;
        if (user.HasScope(MaterialsScopes.ContentPublish)) yield return EditorialPermission.Publish;
        if (user.HasScope(MaterialsScopes.ContentDelete)) yield return EditorialPermission.Delete;
    }
}
