using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Zapis szkicu wersji kursu (<c>PUT /v1/editorial/course-versions/{id}</c>).</summary>
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command, string UserId) : IRequest<Result<CourseSaveResult>>;
