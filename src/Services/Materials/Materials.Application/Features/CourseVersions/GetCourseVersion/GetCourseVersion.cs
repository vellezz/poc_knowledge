using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

/// <summary>Wersja kursu dla panelu (<c>GET /v1/editorial/course-versions/{id}</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;
