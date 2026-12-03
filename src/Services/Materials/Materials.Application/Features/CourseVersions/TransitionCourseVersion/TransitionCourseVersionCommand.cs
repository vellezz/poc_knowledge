using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

public sealed record TransitionCourseVersionCommand(Guid VersionId, string? To, string? Comment) : ICommand<Result<WrittenVersion>>;
