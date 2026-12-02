using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Courses.DeleteCourse;

public sealed record DeleteCourseCommand(Guid CourseId) : ICommand;
