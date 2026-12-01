using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Progress;

namespace Materials.Activity.Domain.CatalogView;

/// <summary>
/// Wersja materiału z Katalogu, tak jak widzi ją Aktywność: dostępna (opublikowana teraz albo kiedyś, nieusuniętego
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

    /// <summary>
    /// Czy zdarzenie o materiale <paramref name="claimedContentId"/> może dotyczyć tej wersji w <paramref name="experience"/>:
    /// <c>null</c> albo powód pominięcia — wersja innego materiału (<c>invalid_value</c>), poza experience (<c>not_in_experience</c>).
    /// </summary>
    public string? Refuses(Guid claimedContentId, string experience)
        => ContentId != claimedContentId ? IgnoreReason.InvalidValue
            : ExperienceAudience.Includes(Experiences, experience) ? null
            : IgnoreReason.NotInExperience;
}
