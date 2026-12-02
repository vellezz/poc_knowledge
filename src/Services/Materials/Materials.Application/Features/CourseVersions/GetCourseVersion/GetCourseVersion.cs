using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;
