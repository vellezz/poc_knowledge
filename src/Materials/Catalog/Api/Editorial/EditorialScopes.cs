using System.Security.Claims;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Auth;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Jedyne miejsce, które tłumaczy zakresy tokenu na uprawnienia redakcyjne obiegu.</summary>
internal static class EditorialScopes
{
    /// <summary>
    /// <c>materials.content.write</c> → zapis i wysłanie do recenzji, <c>materials.content.review</c> → zatwierdzenie
    /// i odrzucenie, <c>materials.content.publish</c> → publikacja, cofnięcie do szkicu i wycofanie,
    /// <c>materials.content.delete</c> → usunięcie materiału albo kursu.
    /// </summary>
    public static EditorialGrants EditorialGrants(this ClaimsPrincipal user)
        => new(user.HasScope(Scopes.ContentWrite), user.HasScope(Scopes.ContentReview), user.HasScope(Scopes.ContentPublish),
            user.HasScope(Scopes.ContentDelete));
}
