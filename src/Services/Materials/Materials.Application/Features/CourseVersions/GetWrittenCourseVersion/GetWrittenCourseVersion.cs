using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetWrittenCourseVersion(Guid VersionId) : IRequest<Result<WrittenCourseVersion>>;
