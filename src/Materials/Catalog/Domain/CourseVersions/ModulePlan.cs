using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;

namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>Moduł w zapisywanym szkicu kursu: tytuł i materiały lekcji w kolejności.</summary>
public sealed record ModulePlan(string Title, IReadOnlyList<ContentId> Lessons);
