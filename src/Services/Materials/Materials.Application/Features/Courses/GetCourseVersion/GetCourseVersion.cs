using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses;

/// <summary>Wersja kursu dla panelu (<c>GET /v1/editorial/course-versions/{id}</c>).</summary>
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;
