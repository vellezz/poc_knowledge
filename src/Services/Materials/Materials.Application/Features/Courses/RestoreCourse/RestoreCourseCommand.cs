using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Courses.RestoreCourse;

/// <summary>Takes a deleted course out of the bin. What readers saw stays withdrawn until somebody publishes it again.</summary>
public sealed record RestoreCourseCommand(Guid CourseId) : ICommand;
