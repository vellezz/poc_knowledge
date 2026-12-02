using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Learners;
using MediatR;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

internal sealed class EnrollInCourseHandler(
    IProcessedClientEventRepository processed, ILearnerRepository learners, IEnrollmentRepository enrollments, ICatalogFacts catalog,
    CourseCompletion courses, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<EnrollInCourseCommand, Result>
{
    public async Task<Result> Handle(EnrollInCourseCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var course = await catalog.GetCourseVersionAsync(command.CourseVersionId, cancellationToken);
        if (course is null || course.CourseId != command.CourseId) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.GetUtcNow()));
        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.GetUtcNow());
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken) ?? enrollments.Add(Enrollment.Enroll(userId, course, command.OccurredAt));
        var result = enrollment.MoveTo(course, command.OccurredAt);
        await courses.NoteEnrollmentAsync(enrollment, course, cancellationToken);
        return result;
    }
}
