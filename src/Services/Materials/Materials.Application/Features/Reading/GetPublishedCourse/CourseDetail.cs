using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

/// <summary>Szczegóły kursu: moduły w kolejności, w nich widoczne lekcje (moduł bez widocznych lekcji jest pomijany).</summary>
[ContractName("ReadingCourseDetail")]
public sealed record CourseDetail(CourseSummary Summary, IReadOnlyList<CourseModuleDto> Modules);
