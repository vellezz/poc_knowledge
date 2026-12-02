using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Learners;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

/// <summary>
/// Sprawdza wersję kursu w Katalogu, dotyka wiersza <see cref="Learner"/> użytkownika, zapisuje na kurs
/// (<see cref="Enrollment.Enroll"/>) albo przenosi istniejący zapis (<see cref="Enrollment.MoveTo"/>; dla nowego zapisu nic nie
/// zmienia). Wyjątki od „jedna komenda, jeden agregat”, opisane: znacznik zdarzenia, wiersz szeregujący i jawny krok kursów
/// (<see cref="CourseCompletion"/>: lekcje ukończone przed zapisem się liczą, <c>CourseCompleted</c> w tym samym żądaniu).
/// </summary>
internal sealed class EnrollInCourseHandler(
    IProcessedClientEventRepository processed, ILearnerRepository learners, IEnrollmentRepository enrollments, ICatalogFacts catalog,
    CourseCompletion courses, ICurrentUser user, IClock clock)
    : ICommandHandler<EnrollInCourse>
{
    public async Task<Result> Handle(EnrollInCourse command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var course = await catalog.GetCourseVersionAsync(command.CourseVersionId, cancellationToken);
        if (course is null || course.CourseId != command.CourseId) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.UtcNow);
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken) ?? enrollments.Add(Enrollment.Enroll(userId, course, command.OccurredAt));
        var result = enrollment.MoveTo(course, command.OccurredAt);
        await courses.NoteEnrollmentAsync(enrollment, course, cancellationToken);
        return result;
    }
}
