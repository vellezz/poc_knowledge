using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyCourseState;

public sealed record GetMyCourseStateQuery(string? Experience, string? Language, Guid CourseId) : IRequest<Result<CourseStateDto>>;
