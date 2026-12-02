using Materials.Domain.Common;

namespace Materials.Application.Tests.Fakes;

/// <summary>Katalog odwołań testów: istnieje język <c>pl</c> i każdy wskazany kod.</summary>
internal sealed class FakeReferenceDirectory : IReferenceDirectory
{
    public Task<LanguageCode?> FindLanguageAsync(string code, CancellationToken ct)
        => Task.FromResult<LanguageCode?>(code == "pl" ? LanguageCode.FromTrusted("pl") : null);

    public Task<IReadOnlySet<string>> ExistingExperiencesAsync(IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => All(codes);

    public Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct) => All(slugs);

    public Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<Guid>>(contentIds.ToHashSet());

    private static Task<IReadOnlySet<string>> All(IReadOnlyCollection<string> codes)
        => Task.FromResult<IReadOnlySet<string>>(codes.ToHashSet(StringComparer.OrdinalIgnoreCase));
}
