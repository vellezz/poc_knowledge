using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeContentVersionRepository : IContentVersionRepository
{
    public List<ContentVersion> Items { get; } = [];

    public Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(v => v.Id == id));

    public Task<ContentVersion?> GetForRevisionAsync(ContentVersionId id, byte[] expectedRowVersion, CancellationToken ct) => GetAsync(id, ct);

    public Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(v => v.ContentId == contentId && v.Language == language && v.State == VersionState.Published));

    public Task<IReadOnlyList<ContentVersion>> ListPublishedAsync(ContentId contentId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ContentVersion>>([.. Items.Where(v => v.ContentId == contentId && v.State == VersionState.Published)]);

    public Task<VersionLine> GetLineAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
    {
        var line = Items.Where(v => v.ContentId == contentId && v.Language == language).ToList();
        return Task.FromResult(new VersionLine(
            line.Count == 0 ? null : VersionNo.FromTrusted(line.Max(v => v.VersionNo.Value)),
            line.Any(v => v.State is VersionState.Draft or VersionState.InReview or VersionState.Approved)));
    }

    public Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
        => Task.FromResult<IReadOnlySet<Guid>>(Items.Where(v => v.State == VersionState.Published && v.Language == language)
            .Select(v => v.ContentId.Value).Where(contentIds.Contains).ToHashSet());

    public Task<bool> IsStaleAsync(ContentVersion version, CancellationToken ct)
        => Task.FromResult(TranslationStaleness.IsStale(version.SourceVersionId?.Value, [.. Items.Where(v => v.ContentId == version.ContentId)
            .Select(v => new VersionLineFact(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange))]));

    public void Add(ContentVersion version) => Items.Add(version);
}
