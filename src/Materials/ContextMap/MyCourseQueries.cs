using Materials.Activity.Application.Reading;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Reading;
using Materials.Catalog.Infrastructure.Queries.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.ContextMap;

/// <summary>Lekcja kursu użytkownika: materiał i to, czy użytkownik go ukończył.</summary>
public sealed record MyLessonDto(Guid LessonId, Guid ContentId, bool Completed);

/// <summary>
/// Zapis na kurs z postępem. <see cref="Lessons"/> to lekcje wersji zapisu, których materiał jest widoczny;
/// <see cref="TotalLessons"/> i <see cref="CompletedLessons"/> liczą tylko je, <see cref="LastLessonId"/> jest podany tylko,
/// gdy jest wśród nich. <see cref="Course"/> to streszczenie obecnie widocznej wersji kursu (tytuł do ekranu).
/// </summary>
public sealed record MyCourseDto(
    Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt,
    int CompletedLessons, int TotalLessons, IReadOnlyList<MyLessonDto> Lessons, CourseSummary Course);

public sealed record MyCourseList(IReadOnlyList<MyCourseDto> Items);

/// <summary>Kursy użytkownika (<c>GET /v1/me/courses</c>), od najnowszego zapisu.</summary>
public sealed record GetMyCourses(ReaderContext Reader, string UserId) : IRequest<Result<MyCourseList>>;

/// <summary>Kurs użytkownika (<c>GET /v1/me/courses/{courseId}</c>); brak zapisu albo kurs niewidoczny → 404.</summary>
public sealed record GetMyCourse(ReaderContext Reader, string UserId, Guid CourseId) : IRequest<Result<MyCourseDto>>;

/// <summary>
/// Kursy „moje” złożone z odczytów Aktywności (zapisy, ukończone materiały) i Katalogu (widoczne kursy, lekcje wersji
/// zapisu, widoczne materiały lekcji) — stała liczba zapytań na żądanie, bez złączeń między schematami.
/// </summary>
internal sealed class MyCourseQueries(ActivityReadService activity, CourseReadService courses, ContentReadService contents)
    : IRequestHandler<GetMyCourses, Result<MyCourseList>>,
      IRequestHandler<GetMyCourse, Result<MyCourseDto>>
{
    public async Task<Result<MyCourseList>> Handle(GetMyCourses request, CancellationToken ct)
    {
        var result = await ComposeAsync(request.Reader, request.UserId, null, ct);
        return result.IsSuccess ? new MyCourseList(result.Value) : result.Failure!;
    }

    public async Task<Result<MyCourseDto>> Handle(GetMyCourse request, CancellationToken ct)
    {
        var result = await ComposeAsync(request.Reader, request.UserId, request.CourseId, ct);
        if (!result.IsSuccess)
            return result.Failure!;
        return result.Value is [var course] ? course : Failure.NotFound($"Kurs '{request.CourseId}' nie istnieje.");
    }

    private async Task<Result<IReadOnlyList<MyCourseDto>>> ComposeAsync(ReaderContext reader, string userId, Guid? courseId, CancellationToken ct)
    {
        if (!await contents.LanguageExistsAsync(reader.Language, ct))
            return Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{reader.Language}' nie istnieje w słowniku języków.");

        var enrollments = await activity.EnrollmentsAsync(userId, courseId, ct);
        if (enrollments.Count == 0)
            return Result<IReadOnlyList<MyCourseDto>>.Success([]);

        var visibleCourses = await courses.GetSummariesByIdsAsync([.. enrollments.Select(e => e.CourseId)], reader.Experience, reader.Language, ct);
        var visible = enrollments.Where(e => visibleCourses.ContainsKey(e.CourseId)).ToList();
        var lessons = await courses.GetLessonsByVersionIdsAsync([.. visible.Select(e => e.CourseVersionId)], ct);
        var lessonContentIds = lessons.Values.SelectMany(l => l).Select(l => l.ContentId).Distinct().ToList();
        var visibleContents = await contents.GetSummariesByIdsAsync(lessonContentIds, reader.Experience, reader.Language, ct);
        var completed = await activity.CompletedAsync(userId, [.. visibleContents.Keys], ct);

        return visible.Select(e =>
        {
            var shown = lessons.GetValueOrDefault(e.CourseVersionId, [])
                .Where(l => visibleContents.ContainsKey(l.ContentId))
                .Select(l => new MyLessonDto(l.LessonId, l.ContentId, completed.Contains(l.ContentId)))
                .ToList();
            var lastLesson = shown.Any(l => l.LessonId == e.LastLessonId) ? e.LastLessonId : null;
            return new MyCourseDto(e.CourseId, e.CourseVersionId, lastLesson, e.EnrolledAt, e.CompletedAt,
                shown.Count(l => l.Completed), shown.Count, shown, visibleCourses[e.CourseId]);
        }).ToList();
    }
}
