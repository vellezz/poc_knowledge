using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

public sealed record GetMyCourseQuery(string? Experience, string? Language, Guid CourseId) : IRequest<Result<MyCourseDto>>;
