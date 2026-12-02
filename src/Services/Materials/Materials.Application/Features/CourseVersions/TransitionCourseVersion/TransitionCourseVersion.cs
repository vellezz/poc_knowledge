using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment) : ICommand, IRerunnableCommand;
