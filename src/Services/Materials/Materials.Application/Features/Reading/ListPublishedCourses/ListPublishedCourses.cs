using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedCourses;

/// <summary>Lista kursów czytelnika (<c>GET /v1/catalog/courses</c>).</summary>
public sealed record ListPublishedCourses(ReaderContext Reader, CourseListQuery Query) : IRequest<Result<Page<CourseSummary>>>;
