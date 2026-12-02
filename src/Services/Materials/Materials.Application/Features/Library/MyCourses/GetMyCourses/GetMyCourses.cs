using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

public sealed record GetMyCourses(ExperienceCode? Experience, LanguageCode? Language) : IRequest<Result<MyCourseList>>;
