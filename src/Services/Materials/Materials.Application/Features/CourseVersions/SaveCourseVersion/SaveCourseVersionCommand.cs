using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SaveCourseVersionCommand(Guid VersionId, long RowVersion, SaveCourseVersionInput Input) : ICommand<Result<SavedCourseVersion>>;
