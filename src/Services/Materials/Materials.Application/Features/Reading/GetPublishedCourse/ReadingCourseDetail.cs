namespace Materials.Application.Features.Reading.GetPublishedCourse;

public sealed record ReadingCourseDetail(CourseSummary Summary, IReadOnlyList<ReadingCourseModuleDto> Modules);
