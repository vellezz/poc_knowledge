using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Application.Tests.Fakes;

/// <summary>Katalog odwołań testów: istnieje język <c>pl</c> i każdy wskazany kod.</summary>
internal sealed class FakeReferenceDirectory : IReferenceDirectory
{
    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct) => Task.FromResult(code.Value == "pl");

    public Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<ExperienceCode>>(codes.ToHashSet());

    public Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct) => All(slugs);

    public Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<Guid>>(contentIds.ToHashSet());

    private static Task<IReadOnlySet<string>> All(IReadOnlyCollection<string> codes)
        => Task.FromResult<IReadOnlySet<string>>(codes.ToHashSet(StringComparer.OrdinalIgnoreCase));
}
