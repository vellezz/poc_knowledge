using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>
/// Uprawnienia redakcyjne działającego użytkownika w postaci wejścia komendy. Ustala je API z zakresów tokenu; o tym,
/// czy wystarczą do operacji, rozstrzyga domena (<see cref="EditorialWorkflow"/>).
/// </summary>
/// <param name="Write">Zapis szkicu i wysłanie do recenzji.</param>
/// <param name="Review">Zatwierdzenie i odrzucenie.</param>
/// <param name="Publish">Publikacja, cofnięcie do szkicu, wycofanie.</param>
/// <param name="Delete">Usunięcie materiału albo kursu.</param>
public sealed record EditorialGrants(bool Write, bool Review, bool Publish, bool Delete)
{
    /// <summary>Wykonawca domenowy z identyfikatorem użytkownika i uprawnieniami z tych zgód.</summary>
    public EditorialActor ToActor(string userId)
    {
        var permissions = new List<EditorialPermission>();
        if (Write)
        {
            permissions.Add(EditorialPermission.Write);
        }

        if (Review)
        {
            permissions.Add(EditorialPermission.Review);
        }

        if (Publish)
        {
            permissions.Add(EditorialPermission.Publish);
        }

        if (Delete)
        {
            permissions.Add(EditorialPermission.Delete);
        }

        return new EditorialActor(userId, permissions);
    }
}
