using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record CourseModuleItem([property: ContractRequired] string Title, IReadOnlyList<Guid> Lessons);
