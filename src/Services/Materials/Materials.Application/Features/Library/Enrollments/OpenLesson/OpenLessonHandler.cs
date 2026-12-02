using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;

namespace Materials.Application.Features.Library.Enrollments.OpenLesson;

/// <summary>
/// Wczytuje zapis na kurs i wersję kursu z zapisu (dostępną w Katalogu i w experience czytelnika) i woła
/// <see cref="Enrollment.OpenLesson"/>. Razem ze skutkiem zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class OpenLessonHandler(
    IProcessedClientEventRepository processed, IEnrollmentRepository enrollments, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : ICommandHandler<OpenLesson>
{
    public async Task<Result> Handle(OpenLesson command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken);
        if (enrollment is null) return EnrollmentErrors.NotEnrolled;
        var course = await catalog.GetCourseVersionAsync(enrollment.CourseVersionId, cancellationToken);
        if (course is null) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        return enrollment.OpenLesson(course, command.LessonId);
    }
}
