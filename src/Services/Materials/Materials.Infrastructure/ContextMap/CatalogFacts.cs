using Materials.Application.Availability;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.CatalogView;

namespace Materials.Infrastructure.ContextMap;

/// <summary>
/// Port Aktywności nad Katalogiem: tłumaczy odpowiedzi <see cref="IAvailableVersions"/> (powierzchnia aplikacji Katalogu)
/// na fakty, w których myśli Aktywność. Reguła dostępności wersji jest Katalogu.
/// </summary>
internal sealed class CatalogFacts(IAvailableVersions catalog) : ICatalogFacts
{
    public async Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct)
        => (await VersionsAsync([versionId], ct)).GetValueOrDefault(versionId);

    public async Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => await VersionsAsync(versionIds, ct);

    private async Task<Dictionary<Guid, VersionFacts>> VersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
        => (await catalog.ContentVersionsAsync(versionIds, ct)).ToDictionary(v => v.VersionId, v => new VersionFacts(
            v.ContentId, v.VersionId, v.Language, v.CompletionPercent, v.CompletionMinSec, v.RequiredQuizIds, v.Experiences));

    public async Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct)
        => [.. (await catalog.ChecklistItemsAsync(versionId, ct)).Select(i => new ChecklistItemRef(i.BlockId, i.ItemId))];

    public async Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct)
        => await catalog.ContentExperiencesAsync(contentId, ct) is { } experiences ? new ContentFacts(contentId, experiences) : null;

    public async Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct)
        => (await CourseVersionsAsync([courseVersionId], ct)).GetValueOrDefault(courseVersionId);

    public async Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => await CourseVersionsAsync(courseVersionIds, ct);

    private async Task<Dictionary<Guid, CourseFacts>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => (await catalog.CourseVersionsAsync(courseVersionIds, ct)).ToDictionary(v => v.VersionId, v => new CourseFacts(
            v.CourseId, v.VersionId, v.Language, [.. v.Lessons.Select(l => new LessonFact(l.LessonId, l.ContentId))], v.Experiences));
}
