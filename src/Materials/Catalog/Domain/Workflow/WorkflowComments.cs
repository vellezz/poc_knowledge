namespace Materials.Catalog.Domain.Workflow;

/// <summary>Komentarze dziennika dla zmian stanu, których użytkownik nie zleca wprost.</summary>
public static class WorkflowComments
{
    /// <summary>Poprzednia opublikowana wersja linii zdjęta przez publikację nowej.</summary>
    public const string Superseded = "superseded";

    /// <summary>Opublikowana wersja zdjęta przez usunięcie rodzica.</summary>
    public const string Deleted = "deleted";
}
