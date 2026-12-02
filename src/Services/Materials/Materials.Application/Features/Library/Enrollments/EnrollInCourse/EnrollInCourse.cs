using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

public sealed record EnrollInCourse(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid CourseId, Guid CourseVersionId)
    : ICommand;
