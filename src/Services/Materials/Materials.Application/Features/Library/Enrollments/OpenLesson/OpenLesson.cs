using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.OpenLesson;

/// <summary>
/// Zdarzenie klienta <c>lesson_opened</c>: ostatnia otwarta lekcja kursu, na który użytkownik jest zapisany. Wysyła je
/// partia (<c>IngestClientEvents</c>).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record OpenLesson(Guid ClientEventId, ExperienceCode Experience, Guid CourseId, Guid LessonId) : ICommand, IRerunnableCommand;
