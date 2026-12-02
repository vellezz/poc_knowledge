using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Enrollments.EnrollInCourse;

/// <summary>
/// Zdarzenie klienta <c>course_enrolled</c>: zapis na kurs w wersji (ponowny zapis przenosi zapis na tę wersję). Wysyła je
/// partia (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record EnrollInCourse(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid CourseId, Guid CourseVersionId)
    : ICommand, IRerunnableCommand;
