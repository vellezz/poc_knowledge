using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

/// <summary>
/// Operacja obiegu wersji kursu wskazana stanem docelowym (<c>POST /v1/editorial/course-versions/{id}/transitions</c>,
/// kontrakt kursów zachowany bez zmian): <c>in_review</c> to wysłanie do recenzji, <c>approved</c> — zatwierdzenie,
/// <c>draft</c> — odrzucenie albo cofnięcie do szkicu, <c>published</c> — publikacja, <c>withdrawn</c> — wycofanie.
/// </summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment) : ICommand, IRerunnableCommand;
