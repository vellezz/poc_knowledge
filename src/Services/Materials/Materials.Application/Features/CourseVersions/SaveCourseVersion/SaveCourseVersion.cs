using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command) : ICommand, IRerunnableCommand;
