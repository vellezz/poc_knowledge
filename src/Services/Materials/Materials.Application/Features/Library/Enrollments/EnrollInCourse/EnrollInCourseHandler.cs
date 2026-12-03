using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Enrollments;
using MediatR;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

internal sealed class EnrollInCourseHandler(
    IUserLock userLock, IEnrollmentRepository enrollments, ICatalogFacts catalog,
    CourseCompletion courses, ICurrentUser user)
    : IRequestHandler<EnrollInCourseCommand, Result>
{
    public async Task<Result> Handle(EnrollInCourseCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var course = await catalog.GetCourseVersionAsync(command.CourseVersionId, cancellationToken);
        if (course is null || course.CourseId != command.CourseId) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        await userLock.TakeAsync(userId, cancellationToken);
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken);
        if (enrollment is null)
        {
            enrollment = Enrollment.Enroll(userId, course, command.OccurredAt);
            enrollments.Add(enrollment);
        }

        enrollment.MoveTo(course, command.OccurredAt);
        await courses.NoteEnrollmentAsync(enrollment, course, cancellationToken);
        return Result.Success();
    }
}
