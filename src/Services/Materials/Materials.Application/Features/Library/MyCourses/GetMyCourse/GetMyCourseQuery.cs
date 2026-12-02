using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

public sealed record GetMyCourseQuery(ExperienceCode? Experience, LanguageCode? Language, Guid CourseId) : IRequest<Result<MyCourseDto>>;
