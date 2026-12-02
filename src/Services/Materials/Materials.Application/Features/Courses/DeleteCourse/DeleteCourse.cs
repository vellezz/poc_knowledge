using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Courses.DeleteCourse;

public sealed record DeleteCourse(Guid CourseId) : ICommand;
