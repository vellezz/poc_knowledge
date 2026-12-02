using Materials.Domain.Codes;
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
    LanguageCode Language,
    int? CompletionPercent,
    int? CompletionMinSec,
    IReadOnlyList<Guid> RequiredQuizIds,
    IReadOnlyList<ExperienceCode> Experiences)
{
    /// <summary>Warunek ukończenia tej wersji.</summary>
    public CompletionPolicy Completion => CompletionPolicy.Create(CompletionPercent, CompletionMinSec, RequiredQuizIds);

    /// <summary>Czy wersja jest przypisana do experience czytelnika.</summary>
    public bool Serves(ExperienceCode experience) => Experiences.Contains(experience);
}
