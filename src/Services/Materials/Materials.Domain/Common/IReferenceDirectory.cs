using Materials.Domain.Codes;
using Materials.Domain.Contents;

namespace Materials.Domain.Common;

public interface IReferenceDirectory
{
    Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct);

    Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct);

    Task<IReadOnlySet<DictionaryCode>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct);

    Task<IReadOnlySet<DictionaryCode>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct);

    Task<IReadOnlySet<ContentId>> ExistingContentsAsync(IReadOnlyCollection<ContentId> contentIds, CancellationToken ct);
}
