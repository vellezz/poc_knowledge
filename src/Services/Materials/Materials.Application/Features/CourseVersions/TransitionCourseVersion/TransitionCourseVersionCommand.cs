using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

public sealed record TransitionCourseVersionCommand(Guid VersionId, string? To, string? Comment) : ICommand<Result<WrittenCourseVersion>>;
