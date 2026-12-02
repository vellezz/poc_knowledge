using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedCourses;

public sealed record ListPublishedCoursesQuery(ExperienceCode? Experience, LanguageCode? Language, CourseListQuery Query)
    : IRequest<Result<Page<CourseSummary>>>;
