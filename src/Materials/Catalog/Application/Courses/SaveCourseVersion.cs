using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Zapis szkicu wersji kursu (<c>PUT /admin/course-versions/{id}</c>).</summary>
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command, string UserId) : IRequest<Result<CourseSaveResult>>;
