using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeReferenceDirectory : IReferenceDirectory
{
    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct) => Task.FromResult(code.Value == "pl");

    public Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<ExperienceCode>>(codes.ToHashSet());

    public Task<IReadOnlySet<DictionaryCode>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<DictionaryCode>>(codes.ToHashSet());

    public Task<IReadOnlySet<DictionaryCode>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<DictionaryCode>>(codes.ToHashSet());

    public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct) => All(slugs);

    public Task<IReadOnlySet<ContentId>> ExistingContentsAsync(IReadOnlyCollection<ContentId> contentIds, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<ContentId>>(contentIds.ToHashSet());

    private static Task<IReadOnlySet<string>> All(IReadOnlyCollection<string> codes)
        => Task.FromResult<IReadOnlySet<string>>(codes.ToHashSet(StringComparer.OrdinalIgnoreCase));
}
