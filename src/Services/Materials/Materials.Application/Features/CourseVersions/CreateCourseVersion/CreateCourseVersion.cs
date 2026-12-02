using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

/// <summary>
/// Nowa wersja kursu: pusty szkic, kopia albo tłumaczenie (<c>POST /v1/editorial/courses/{id}/versions</c>). Wynik to
/// identyfikator wersji.
/// </summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateCourseVersion(Guid CourseId, string? Language, Guid? FromVersionId) : ICommand<Result<Guid>>, IRerunnableCommand;
