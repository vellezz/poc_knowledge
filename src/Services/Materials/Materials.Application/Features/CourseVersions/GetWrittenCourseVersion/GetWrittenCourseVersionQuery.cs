using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

public sealed record GetWrittenCourseVersionQuery(Guid VersionId) : IRequest<Result<WrittenCourseVersion>>;
