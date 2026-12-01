namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Uprawnienie redakcyjne wymagane przez operację redakcyjną (zapis szkicu, przejście obiegu, usunięcie). Domena nie wie, skąd pochodzi (zakresy tokenu mapuje API);
/// wie tylko, które przejście wymaga którego uprawnienia (<see cref="EditorialWorkflow"/>).
/// </summary>
public enum EditorialPermission
{
    /// <summary>Zapis szkicu i wysłanie go do recenzji.</summary>
    Write,

    /// <summary>Recenzja: zatwierdzenie albo odrzucenie.</summary>
    Review,

    /// <summary>Publikacja, cofnięcie zatwierdzonej do szkicu, wycofanie opublikowanej.</summary>
    Publish,

    /// <summary>Usunięcie materiału albo kursu.</summary>
    Delete,
}
