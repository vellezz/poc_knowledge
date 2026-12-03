using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedCourses;

public sealed record ListPublishedCoursesQuery(string? Experience, string? Language, CourseListFilter Query)
    : IRequest<Result<Page<CourseSummary>>>;
