using Materials.Activity.Application.Ports;

namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Wspólne sprawdzenia zdarzeń wobec faktów z Katalogu. Fakty są zapamiętywane na czas żądania (zakres DI): partia
/// wielu zdarzeń tej samej wersji pyta Katalog raz. Z tej samej pamięci korzystają ukończenia i kursy.
/// </summary>
internal sealed class EventChecks(ICatalogFacts catalog)
{
    public const int MaxTimeSpentDeltaSec = 86_400;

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

    /// <summary>
    /// Zapis na kurs: wymagane <c>CourseId</c> i <c>CourseVersionId</c> (<c>invalid_value</c>); wersja dostępna i należąca
    /// do tego kursu (<c>unknown_course</c>) oraz przypisana do experience z tokenu (<c>not_in_experience</c>).
    /// </summary>
    public async Task<Preparation> CourseAsync(IncomingEvent incoming, CancellationToken ct)
    {
        if (incoming.Event is not { CourseId: { } courseId, CourseVersionId: { } courseVersionId })
            return Preparation.Ignore(IgnoreReason.InvalidValue);

        var course = await CourseVersionAsync(courseVersionId, ct);
        if (course is null || course.CourseId != courseId)
            return Preparation.Ignore(IgnoreReason.UnknownCourse);
        return course.Experiences.Contains(incoming.Experience, StringComparer.Ordinal)
            ? Preparation.For(course)
            : Preparation.Ignore(IgnoreReason.NotInExperience);
    }

    /// <summary>Pozycje list do odhaczania wersji (czytane tylko dla zdarzeń <c>checklist_item</c>, raz na wersję).</summary>
    public async Task<IReadOnlyList<ChecklistItemRef>> ChecklistItemsAsync(Guid versionId, CancellationToken ct)
    {
        if (!_checklists.TryGetValue(versionId, out var items))
            _checklists[versionId] = items = await catalog.GetChecklistItemsAsync(versionId, ct);
        return items;
    }

    /// <summary>
    /// Zdarzenie dotyczące konkretnej wersji: wymagane <c>ContentId</c> i <c>VersionId</c>; wersja dostępna
    /// (<c>unknown_content</c>), należąca do tego materiału (<c>invalid_value</c>) i przypisana do experience z tokenu
    /// (<c>not_in_experience</c>).
    /// </summary>
    public async Task<Preparation> VersionAsync(IncomingEvent incoming, CancellationToken ct)
    {
        if (incoming.Event is not { ContentId: { } contentId, VersionId: { } versionId })
            return Preparation.Ignore(IgnoreReason.InvalidValue);

        if (!_versions.TryGetValue(versionId, out var version))
            _versions[versionId] = version = await catalog.GetVersionAsync(versionId, ct);

        if (version is null)
            return Preparation.Ignore(IgnoreReason.UnknownContent);
        if (version.ContentId != contentId)
            return Preparation.Ignore(IgnoreReason.InvalidValue);
        return version.Experiences.Contains(incoming.Experience, StringComparer.Ordinal)
            ? Preparation.For(version)
            : Preparation.Ignore(IgnoreReason.NotInExperience);
    }

    /// <summary>Zdarzenie dotyczące materiału jako całości (ulubione, ocena): wymagane <c>ContentId</c>; reszta jak wyżej.</summary>
    public async Task<Preparation> ContentAsync(IncomingEvent incoming, CancellationToken ct)
    {
        if (incoming.Event.ContentId is not { } contentId)
            return Preparation.Ignore(IgnoreReason.InvalidValue);

        if (!_contents.TryGetValue(contentId, out var content))
            _contents[contentId] = content = await catalog.GetContentAsync(contentId, ct);

        if (content is null)
            return Preparation.Ignore(IgnoreReason.UnknownContent);
        return content.Experiences.Contains(incoming.Experience, StringComparer.Ordinal)
            ? Preparation.Ready
            : Preparation.Ignore(IgnoreReason.NotInExperience);
    }
}
