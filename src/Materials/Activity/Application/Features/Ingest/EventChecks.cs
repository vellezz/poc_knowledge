using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.ClientEvents;

namespace Materials.Activity.Application.Features.Ingest;

/// <summary>
/// Sprawdzenia zdarzeń wobec faktów z Katalogu (reguły w <see cref="VersionFacts"/>, <see cref="ContentFacts"/>,
/// <see cref="CourseFacts"/>). Fakty są zapamiętywane na czas żądania (zakres DI): partia wielu zdarzeń tej samej wersji
/// pyta Katalog raz. Z tej samej pamięci korzystają ukończenia i kursy.
/// </summary>
internal sealed class EventChecks(ICatalogFacts catalog)
{
    private readonly Dictionary<Guid, VersionFacts?> _versions = [];
    private readonly Dictionary<Guid, ContentFacts?> _contents = [];
    private readonly Dictionary<Guid, IReadOnlyList<ChecklistItemRef>> _checklists = [];
    private readonly Dictionary<Guid, CourseFacts?> _courses = [];

    /// <summary>Fakty wersji kursu (dostępnej: opublikowanej teraz albo kiedyś, z nieusuniętego kursu) albo <c>null</c>.</summary>
    public async Task<CourseFacts?> CourseVersionAsync(Guid courseVersionId, CancellationToken ct)
    {
        if (!_courses.TryGetValue(courseVersionId, out var course))
            _courses[courseVersionId] = course = await catalog.GetCourseVersionAsync(courseVersionId, ct);
        return course;
    }

    /// <summary>
    /// Fakty wielu wersji kursów: brakujące w pamięci żądania jednym wywołaniem portu; niedostępnych nie ma w wyniku.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, CourseFacts>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        var missing = courseVersionIds.Where(id => !_courses.ContainsKey(id)).Distinct().ToList();
        if (missing.Count > 0)
        {
            var found = await catalog.GetCourseVersionsAsync(missing, ct);
            foreach (var id in missing)
                _courses[id] = found.GetValueOrDefault(id);
        }

        return courseVersionIds.Distinct()
            .Where(id => _courses[id] is not null)
            .ToDictionary(id => id, id => _courses[id]!);
    }

    /// <summary>Zapis na kurs: wersja dostępna (<c>unknown_course</c>), tego kursu i w experience czytelnika (<see cref="CourseFacts.Refuses"/>).</summary>
    public async Task<Preparation> CourseAsync(EnrollInCourse e, string experience, CancellationToken ct)
    {
        if (await CourseVersionAsync(e.CourseVersionId, ct) is not { } course)
            return Preparation.Ignore(IgnoreReason.UnknownCourse);
        return course.Refuses(e.CourseId, experience) is { } reason ? Preparation.Ignore(reason) : Preparation.For(course);
    }

    /// <summary>Pozycje list do odhaczania wersji (czytane tylko dla zdarzeń <c>checklist_item</c>, raz na wersję).</summary>
    public async Task<IReadOnlyList<ChecklistItemRef>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        if (!_checklists.TryGetValue(versionId, out var items))
            _checklists[versionId] = items = await catalog.GetChecklistItemsAsync(versionId, ct);
        return items;
    }

    /// <summary>
    /// Zdarzenie dotyczące konkretnej wersji: wersja dostępna (<c>unknown_content</c>), tego materiału i w experience czytelnika
    /// (<see cref="VersionFacts.Refuses"/>).
    /// </summary>
    public async Task<Preparation> VersionAsync(ContentVersionEvent e, string experience, CancellationToken ct)
    {
        if (!_versions.TryGetValue(e.VersionId, out var version))
            _versions[e.VersionId] = version = await catalog.GetVersionAsync(e.VersionId, ct);

        if (version is null)
            return Preparation.Ignore(IgnoreReason.UnknownContent);
        return version.Refuses(e.ContentId, experience) is { } reason ? Preparation.Ignore(reason) : Preparation.For(version);
    }

    /// <summary>Zdarzenie dotyczące materiału jako całości (ulubione, ocena): materiał dostępny i w experience czytelnika.</summary>
    public async Task<Preparation> ContentAsync(Guid contentId, string experience, CancellationToken ct)
    {
        if (!_contents.TryGetValue(contentId, out var content))
            _contents[contentId] = content = await catalog.GetContentAsync(contentId, ct);

        if (content is null)
            return Preparation.Ignore(IgnoreReason.UnknownContent);
        return content.Serves(experience) ? Preparation.Ready : Preparation.Ignore(IgnoreReason.NotInExperience);
    }
}
