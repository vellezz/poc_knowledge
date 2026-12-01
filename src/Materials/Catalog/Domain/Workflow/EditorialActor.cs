namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Kto wykonuje operację redakcyjną: identyfikator użytkownika (do dziennika obiegu) i rola z tokenu. Jedyne miejsce,
/// które wie, jaka rola daje jakie uprawnienie (D5); nieznana rola nie daje żadnego.
/// </summary>
public sealed record EditorialActor(string UserId, string Role)
{
    public bool Has(EditorialPermission permission) => (Role, permission) switch
    {
        (EditorialRoles.Operator, _) => true,
        (EditorialRoles.Author, EditorialPermission.Submit) => true,
        (EditorialRoles.Editor, EditorialPermission.Submit or EditorialPermission.Publish) => true,
        (EditorialRoles.Reviewer, EditorialPermission.Review) => true,
        _ => false,
    };
}
