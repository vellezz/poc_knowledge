using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Nowa wersja kursu: pusty szkic, kopia albo tłumaczenie (<c>POST /v1/editorial/courses/{id}/versions</c>).</summary>
public sealed record CreateCourseVersion(Guid CourseId, string? Language, Guid? FromVersionId, string UserId) : IRequest<Result<CourseVersionCreated>>;
