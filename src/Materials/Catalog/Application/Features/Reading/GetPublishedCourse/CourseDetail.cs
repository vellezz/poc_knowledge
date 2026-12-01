namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Szczegóły kursu: moduły w kolejności, w nich widoczne lekcje (moduł bez widocznych lekcji jest pomijany).</summary>
public sealed record CourseDetail(CourseSummary Summary, IReadOnlyList<CourseModuleDto> Modules);
