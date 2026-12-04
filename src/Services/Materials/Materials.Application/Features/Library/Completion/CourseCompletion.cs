using Materials.Application.Features.Library.Ports;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Features.Library.Completion;

internal sealed class CourseCompletion(IEnrollmentRepository enrollments, IContentProgressRepository progresses, ICatalogFacts catalog)
{
    public async Task NoteContentsCompletedAsync(UserId userId, IReadOnlyCollection<ContentProgress> changed, CancellationToken ct)
    {
        var completedNow = changed.Where(p => p.CompletedAt is not null).ToList();
        if (completedNow.Count == 0) return;
        var open = await enrollments.OpenOfUserAsync(userId, ct);
        var courses = await catalog.GetCourseVersionsAsync([.. open.Select(e => e.CourseVersionId).Distinct()], ct);
        foreach (var enrollment in open)
            if (courses.TryGetValue(enrollment.CourseVersionId, out var course) && completedNow.Exists(p => course.Teaches(p.ContentId)))
                enrollment.CompleteWhenLessonsCompleted(course, await LessonsCompletedAsync(userId, course, completedNow, ct));
    }

    public async Task NoteEnrollmentAsync(Enrollment enrollment, CourseFacts course, CancellationToken ct)
        => enrollment.CompleteWhenLessonsCompleted(course, await LessonsCompletedAsync(enrollment.UserId, course, [], ct));

    private async Task<IReadOnlyCollection<CompletedContent>> LessonsCompletedAsync(
        UserId userId, CourseFacts course, IReadOnlyCollection<ContentProgress> completedNow, CancellationToken ct)
    {
        var stored = await progresses.CompletedAmongAsync(userId, course.Completion.RequiredContents, ct);
        return [.. stored.Where(s => !completedNow.Any(p => p.ContentId == s.ContentId)), .. completedNow.Select(p => new CompletedContent(p.ContentId, p.CompletedAt!.Value))];
    }
}
