using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;

namespace Materials.Application.Library.Features.Enrollments.EnrollInCourse;

/// <summary>
/// Sprawdza wersję kursu w Katalogu i przenosi istniejący zapis (<see cref="Enrollment.MoveTo"/>) albo zapisuje na kurs
/// (<see cref="Enrollment.Enroll"/>). Razem ze skutkiem zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class EnrollInCourseHandler(
    IProcessedClientEventRepository processed, IEnrollmentRepository enrollments, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : ICommandHandler<EnrollInCourse>
{
    public async Task<Result> Handle(EnrollInCourse command, CancellationToken cancellationToken)
    {
        var userId = user.LibraryUserId();
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var course = await catalog.GetCourseVersionAsync(command.CourseVersionId, cancellationToken);
        if (course is null || course.CourseId != command.CourseId) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken);
        if (enrollment is not null) return enrollment.MoveTo(course, command.OccurredAt);
        enrollments.Add(Enrollment.Enroll(userId, course, command.OccurredAt));
        return Result.Success();
    }
}
