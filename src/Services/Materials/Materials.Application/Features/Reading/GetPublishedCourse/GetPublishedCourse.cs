using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

/// <summary>Szczegóły kursu (<c>GET /v1/catalog/courses/{slug}</c>).</summary>
public sealed record GetPublishedCourse(ReaderContext Reader, string Slug) : IRequest<Result<CourseDetail>>;
