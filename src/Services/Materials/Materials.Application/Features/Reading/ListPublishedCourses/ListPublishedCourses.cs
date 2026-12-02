using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedCourses;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record ListPublishedCourses(ExperienceCode? Experience, LanguageCode? Language, CourseListQuery Query)
    : IRequest<Result<Page<CourseSummary>>>;
