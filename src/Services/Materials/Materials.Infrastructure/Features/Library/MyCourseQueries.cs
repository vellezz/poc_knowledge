using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Library.MyCourses;
using Materials.Application.Features.Library.MyCourses.GetMyCourse;
using Materials.Application.Features.Library.MyCourses.GetMyCourses;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>
/// Kursy „moje” złożone z odczytów biblioteki (zapisy, ukończone materiały) i odczytów czytelnika (widoczne kursy, lekcje
/// wersji zapisu, widoczne materiały lekcji) — stała liczba zapytań na żądanie.
/// </summary>
internal sealed class MyCourseQueries(ActivityReader activity, ContentReadService contents, CourseReadService courses)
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
