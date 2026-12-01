using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Lista kursów czytelnika (<c>GET /v1/catalog/courses</c>).</summary>
public sealed record ListPublishedCourses(ReaderContext Reader, CourseListQuery Query) : IRequest<Result<Page<CourseSummary>>>;
