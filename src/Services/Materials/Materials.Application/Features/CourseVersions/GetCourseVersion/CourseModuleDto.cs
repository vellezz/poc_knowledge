using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

[ContractName("CoursesCourseModuleDto")]
public sealed record CourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);
