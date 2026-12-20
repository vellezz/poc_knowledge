using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Courses.DuplicateCourse;

/// <summary>A new course that starts as a draft copied from the given version, lessons included.</summary>
public sealed record DuplicateCourseCommand(Guid VersionId) : ICommand<Result<DuplicatedCourse>>;
