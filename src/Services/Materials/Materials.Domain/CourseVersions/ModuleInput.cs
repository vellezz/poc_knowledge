namespace Materials.Domain.CourseVersions;

public sealed record ModuleInput(string? Title, IReadOnlyList<Guid> Lessons);
