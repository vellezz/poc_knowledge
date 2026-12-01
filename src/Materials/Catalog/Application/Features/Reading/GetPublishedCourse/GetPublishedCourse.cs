using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Szczegóły kursu (<c>GET /v1/catalog/courses/{slug}</c>).</summary>
public sealed record GetPublishedCourse(ReaderContext Reader, string Slug) : IRequest<Result<CourseDetail>>;
