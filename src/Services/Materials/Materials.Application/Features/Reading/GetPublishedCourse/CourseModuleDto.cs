using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

[ContractName("ReadingCourseModuleDto")]
public sealed record CourseModuleDto(Guid Id, string Title, IReadOnlyList<CourseLessonDto> Lessons);
