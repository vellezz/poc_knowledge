using Materials.Domain.Courses;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;

namespace Materials.Domain.CourseVersions;

/// <summary>Moduł w zapisywanym szkicu kursu: tytuł i materiały lekcji w kolejności.</summary>
public sealed record ModulePlan(string Title, IReadOnlyList<ContentId> Lessons);
