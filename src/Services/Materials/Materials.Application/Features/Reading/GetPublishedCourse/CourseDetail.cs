using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

[ContractName("ReadingCourseDetail")]
public sealed record CourseDetail(CourseSummary Summary, IReadOnlyList<CourseModuleDto> Modules);
