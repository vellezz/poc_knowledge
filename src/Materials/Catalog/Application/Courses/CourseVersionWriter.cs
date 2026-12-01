using Materials.Catalog.Domain.Model;

namespace Materials.Catalog.Application.Courses;

/// <summary>
/// Przenosi dane komendy na wczytaną (śledzoną) wersję kursu. Experience i tagi są zastępowane w całości.
/// Moduły są dopasowywane po pozycji, a lekcje w module po <c>ContentId</c>: lekcja, która zostaje w tym samym
/// module, zachowuje <c>Id</c> (Aktywność przechowuje <c>LastLessonId</c>); lekcja przeniesiona do innego modułu
/// albo dodana na nowo dostaje nowe <c>Id</c>. Nowe wiersze dostają klucz od EF.
/// </summary>
internal static class CourseVersionWriter
{
    public static void Apply(CourseVersion version, CourseData data)
    {
        version.Title = data.Title;
        version.Summary = data.Summary;
        version.DurationSec = data.DurationSec;
        version.Level = data.Level;
        version.AgeBand = data.AgeBand;
        version.ReviewDueAt = data.ReviewDueAt;
        version.IsMajorChange = data.IsMajorChange;

        Replace(version.Experiences, data.Experiences.Select(code => new CourseVersionExperience { ExperienceCode = code }));
        Replace(version.Tags, data.Tags.Select(code => new CourseVersionTag { TagCode = code }));
        ApplyModules(version, data.Modules);
    }

    private static void ApplyModules(CourseVersion version, IReadOnlyList<CourseModuleItem> items)
    {
        var existing = version.Modules.OrderBy(m => m.Order).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            var module = i < existing.Count ? existing[i] : new CourseModule();
            module.Order = i;
            module.Title = items[i].Title;
            ApplyLessons(module, items[i].Lessons);
            if (i >= existing.Count)
            {
                version.Modules.Add(module);
            }
        }

        foreach (var removed in existing.Skip(items.Count))
        {
            version.Modules.Remove(removed);
        }
    }

    private static void ApplyLessons(CourseModule module, IReadOnlyList<Guid> contentIds)
    {
        var kept = module.Lessons.ToDictionary(l => l.ContentId);
        for (var j = 0; j < contentIds.Count; j++)
        {
            if (kept.Remove(contentIds[j], out var lesson))
            {
                lesson.Order = j;
            }
            else
            {
                module.Lessons.Add(new Lesson { ContentId = contentIds[j], Order = j });
            }
        }

        foreach (var removed in kept.Values)
        {
            module.Lessons.Remove(removed);
        }
    }

    /// <summary>Usunięte z kolekcji wiersze EF kasuje jako osierocone (relacja wymagana), nowe wstawia.</summary>
    private static void Replace<T>(List<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        collection.AddRange(items);
    }
}
