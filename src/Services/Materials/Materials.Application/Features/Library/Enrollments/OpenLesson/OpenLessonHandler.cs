using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using MediatR;

namespace Materials.Application.Features.Library.Enrollments.OpenLesson;

internal sealed class OpenLessonHandler(
    IProcessedClientEventRepository processed, IEnrollmentRepository enrollments, ICatalogFacts catalog, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<OpenLessonCommand, Result>
{
    public async Task<Result> Handle(OpenLessonCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var enrollment = await enrollments.FindAsync(userId, command.CourseId, cancellationToken);
        if (enrollment is null) return EnrollmentErrors.NotEnrolled;
        var course = await catalog.GetCourseVersionAsync(enrollment.CourseVersionId, cancellationToken);
        if (course is null) return EnrollmentErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.GetUtcNow()));
        return enrollment.OpenLesson(course, command.LessonId);
    }
}
