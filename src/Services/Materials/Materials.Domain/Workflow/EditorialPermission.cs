namespace Materials.Domain.Workflow;

/// <summary>
/// Uprawnienie redakcyjne wymagane przez operację redakcyjną (zapis szkicu, operacja obiegu, usunięcie). Domena nie wie,
/// skąd pochodzi (zakresy tokenu mapuje warstwa aplikacji); wie, która operacja wymaga którego uprawnienia.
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
