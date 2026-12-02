using Materials.Domain.Codes;
using Materials.Domain.Library.Progress;

namespace Materials.Domain.Library.CatalogView;

public sealed record VersionFacts(
    Guid ContentId,
    Guid VersionId,
    LanguageCode Language,
    int? CompletionPercent,
    int? CompletionMinSec,
    IReadOnlyList<Guid> RequiredQuizIds,
    IReadOnlyList<ExperienceCode> Experiences)
{
    public CompletionPolicy Completion => CompletionPolicy.Create(CompletionPercent, CompletionMinSec, RequiredQuizIds);

    public bool Serves(ExperienceCode experience) => Experiences.Contains(experience);
}
