using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record EnrollInCourse(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid CourseId, Guid CourseVersionId)
    : ICommand, IRerunnableCommand;
