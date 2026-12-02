using Materials.Domain.Codes;

namespace Materials.Domain.Common;

public interface IReferenceDirectory
{
    Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct);

    Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct);

    Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
