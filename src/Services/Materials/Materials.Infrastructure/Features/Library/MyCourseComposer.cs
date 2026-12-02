using Materials.Application.Features.Library.MyCourses;
using Materials.Infrastructure.Features.Reading;

namespace Materials.Infrastructure.Features.Library;

/// <summary>
/// Kursy „moje” złożone z odczytów biblioteki (zapisy, ukończone materiały) i odczytów czytelnika (widoczne kursy, lekcje
/// wersji zapisu, widoczne materiały lekcji) — stała liczba zapytań na żądanie. Wspólne dla listy i jednego kursu.
/// </summary>
internal sealed class MyCourseComposer(ActivityReader activity, ContentSummaryReader contents, CourseSummaryReader courses)
{
    /// <summary>Zapisy użytkownika (wszystkie albo na <paramref name="courseId"/>) na kursy widoczne teraz, z postępem.</summary>
    public async Task<IReadOnlyList<MyCourseDto>> ComposeAsync(ReaderContext reader, string userId, Guid? courseId, CancellationToken ct)
    {
        var enrollments = await activity.EnrollmentsAsync(userId, courseId, ct);
        if (enrollments.Count == 0) return [];

        var visibleCourses = await courses.ByIdsAsync([.. enrollments.Select(e => e.CourseId)], reader, ct);
        var visible = enrollments.Where(e => visibleCourses.ContainsKey(e.CourseId)).ToList();
        var lessons = await courses.LessonsByVersionIdsAsync([.. visible.Select(e => e.CourseVersionId)], ct);
        var lessonContentIds = lessons.Values.SelectMany(l => l).Select(l => l.ContentId).Distinct().ToList();
        var visibleContents = await contents.ByIdsAsync(lessonContentIds, reader, ct);
        var completed = await activity.CompletedAsync(userId, [.. visibleContents.Keys], ct);

        return [.. visible.Select(e =>
        {
            var shown = lessons.GetValueOrDefault(e.CourseVersionId, [])
                .Where(l => visibleContents.ContainsKey(l.ContentId))
                .Select(l => new MyLessonDto(l.LessonId, l.ContentId, completed.Contains(l.ContentId)))
                .ToList();
            var lastLesson = shown.Any(l => l.LessonId == e.LastLessonId) ? e.LastLessonId : null;
            return new MyCourseDto(e.CourseId, e.CourseVersionId, lastLesson, e.EnrolledAt, e.CompletedAt,
                shown.Count(l => l.Completed), shown.Count, shown, visibleCourses[e.CourseId]);
        })];
    }
}
