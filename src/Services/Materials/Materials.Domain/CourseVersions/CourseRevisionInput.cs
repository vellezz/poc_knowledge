namespace Materials.Domain.CourseVersions;

public sealed record CourseRevisionInput(
    string? Title, string? Summary, int? DurationSec, string? Level, string? AgeBand, DateOnly? ReviewDueAt,
    IReadOnlyList<string?>? Experiences, IReadOnlyList<string?>? Tags, IReadOnlyList<ModuleInput>? Modules);
