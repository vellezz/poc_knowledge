using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeCourseVersionRepository : ICourseVersionRepository
{
    public List<CourseVersion> Items { get; } = [];

    public Task<CourseVersion?> GetAsync(CourseVersionId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(v => v.Id == id));

    public Task<CourseVersion?> GetForRevisionAsync(CourseVersionId id, CancellationToken ct) => GetAsync(id, ct);

    public Task<CourseVersion?> FindPublishedAsync(CourseId courseId, LanguageCode language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(v => v.CourseId == courseId && v.Language == language && v.State == VersionState.Published));

    public Task<IReadOnlyList<CourseVersion>> ListDueForPublicationAsync(DateTimeOffset now, int atMost, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CourseVersion>>([.. Items.Where(v => v.State == VersionState.Approved && v.PublishAt <= now).OrderBy(v => v.PublishAt).Take(atMost)]);

    public Task<IReadOnlyList<CourseVersion>> ListPublishedAsync(CourseId courseId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CourseVersion>>([.. Items.Where(v => v.CourseId == courseId && v.State == VersionState.Published)]);

    public Task<VersionLine> GetLineAsync(CourseId courseId, LanguageCode language, CancellationToken ct)
    {
        var line = Items.Where(v => v.CourseId == courseId && v.Language == language).ToList();
        return Task.FromResult(new VersionLine(
            line.Count == 0 ? null : VersionNo.FromStored(line.Max(v => v.VersionNo.Value)),
            line.Any(v => v.State is VersionState.Draft or VersionState.InReview or VersionState.Approved)));
    }

    public Task<bool> IsStaleAsync(CourseVersion version, CancellationToken ct)
        => Task.FromResult(TranslationStaleness.IsStale(version.SourceVersionId?.Value, [.. Items.Where(v => v.CourseId == version.CourseId)
            .Select(v => new VersionLineFact(v.Id.Value, v.Language, v.VersionNo.Value, v.State))]));

    public Task<bool> IsSourceOfAnotherAsync(CourseVersionId id, CancellationToken ct) => Task.FromResult(Items.Any(v => v.SourceVersionId == id));

    public Task<CourseVersionId?> FindCurrentSourceAsync(CourseVersion version, CancellationToken ct)
    {
        var source = Items.SingleOrDefault(v => v.Id == version.SourceVersionId);
        return Task.FromResult(Items
            .Where(v => v.CourseId == version.CourseId && v.Language == source?.Language && (v.State is VersionState.Published or VersionState.Withdrawn))
            .MaxBy(v => v.VersionNo)?.Id);
    }

    public void Add(CourseVersion version) => Items.Add(version);

    public void Remove(CourseVersion version) => Items.Remove(version);
}
