using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.OpenLesson;

public sealed record OpenLessonCommand(Guid ClientEventId, ExperienceCode Experience, Guid CourseId, Guid LessonId) : IClientEventCommand;
