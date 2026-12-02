using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

public sealed record GetWrittenCourseVersion(Guid VersionId) : IRequest<Result<WrittenCourseVersion>>;
