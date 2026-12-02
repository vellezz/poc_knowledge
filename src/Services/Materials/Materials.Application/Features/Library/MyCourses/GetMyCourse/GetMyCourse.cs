using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourse(ExperienceCode? Experience, LanguageCode? Language, Guid CourseId) : IRequest<Result<MyCourseDto>>;
