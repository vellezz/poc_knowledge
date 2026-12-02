using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.OpenLesson;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record OpenLesson(Guid ClientEventId, ExperienceCode Experience, Guid CourseId, Guid LessonId) : ICommand, IRerunnableCommand;
