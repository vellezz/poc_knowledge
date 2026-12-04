using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

public sealed record GetCourseVersionQuery(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;
