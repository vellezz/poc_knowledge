using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses;

/// <summary>Zapis szkicu wersji kursu (<c>PUT /v1/editorial/course-versions/{id}</c>).</summary>
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command, string UserId, EditorialGrants Grants) : IRequest<Result<CourseSaveResult>>;
