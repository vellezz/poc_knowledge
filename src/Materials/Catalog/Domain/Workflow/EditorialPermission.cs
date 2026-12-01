namespace Materials.Catalog.Domain.Workflow;

/// <summary>Uprawnienie wymagane przez przejście obiegu.</summary>
public enum EditorialPermission
{
    /// <summary>Wysłanie szkicu do recenzji.</summary>
    Submit,

    /// <summary>Recenzja: zatwierdzenie albo odrzucenie.</summary>
    Review,

    /// <summary>Publikacja, cofnięcie zatwierdzonej do szkicu, wycofanie opublikowanej.</summary>
    Publish,
}
