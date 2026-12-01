using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Wersja kursu dla panelu (<c>GET /admin/course-versions/{id}</c>).</summary>
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;
