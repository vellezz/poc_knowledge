using Materials.Domain.BuildingBlocks;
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

    public Result Admits(Guid contentId, ExperienceCode experience)
    {
        if (ContentId != contentId) return LibraryErrors.VersionOfAnotherContent;
        if (!Serves(experience)) return LibraryErrors.NotInExperience;
        return Result.Success();
    }
}
