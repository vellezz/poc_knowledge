using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Reading;

/// <summary>Szczegóły kursu (<c>GET /v1/courses/{slug}</c>).</summary>
public sealed record GetPublishedCourse(ReaderContext Reader, string Slug) : IRequest<Result<CourseDetail>>;
