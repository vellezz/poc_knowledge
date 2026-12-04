using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

public sealed record GetMyCoursesQuery(string? Experience, string? Language) : IRequest<Result<ItemList<MyCourseDto>>>;
