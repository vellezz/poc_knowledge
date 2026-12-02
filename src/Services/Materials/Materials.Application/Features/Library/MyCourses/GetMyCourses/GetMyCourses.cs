using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourses(ExperienceCode? Experience, LanguageCode? Language) : IRequest<Result<MyCourseList>>;
