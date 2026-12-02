using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Courses.CreateCourse;

public sealed record CreateCourseCommand(string? Slug) : ICommand<Result<Guid>>;
