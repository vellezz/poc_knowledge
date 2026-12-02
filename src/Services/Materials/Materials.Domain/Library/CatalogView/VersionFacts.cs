using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;

namespace Materials.Domain.Library.CatalogView;

/// <summary>
/// Wersja materiału z katalogu, tak jak widzi ją biblioteka: dostępna (opublikowana teraz albo kiedyś, nieusuniętego
/// materiału), z językiem, warunkiem ukończenia i experience.
/// </summary>
/// <param name="Experiences">Kody experience, do których przypisana jest wersja.</param>
/// <param name="RequiredQuizIds">Quizy wymagane do ukończenia (D19: GUID).</param>
public sealed record VersionFacts(
    Guid ContentId,
    Guid VersionId,
    string Language,
    int? CompletionPercent,
    int? CompletionMinSec,
    IReadOnlyList<Guid> RequiredQuizIds,
    IReadOnlyList<string> Experiences)
{
    /// <summary>Warunek ukończenia tej wersji.</summary>
    public CompletionPolicy Completion => CompletionPolicy.Create(CompletionPercent, CompletionMinSec, RequiredQuizIds);

    /// <summary>Czy wersja jest przypisana do experience czytelnika (kody porównywane dokładnie).</summary>
    public bool Serves(string experience) => ExperienceAudience.Includes(Experiences, experience);
}
