using Materials.Catalog.Domain.Contents;

namespace Materials.Catalog.Domain.Courses;

/// <summary>Moduł w zapisywanym szkicu kursu: tytuł i materiały lekcji w kolejności.</summary>
public sealed record ModulePlan(string Title, IReadOnlyList<ContentId> Lessons);
