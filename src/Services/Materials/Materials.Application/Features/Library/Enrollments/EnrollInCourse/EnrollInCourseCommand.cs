using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

public sealed record EnrollInCourseCommand(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid CourseId, Guid CourseVersionId)
    : IClientEventCommand;
