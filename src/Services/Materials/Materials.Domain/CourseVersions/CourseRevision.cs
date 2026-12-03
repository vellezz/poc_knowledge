using Materials.Domain.Codes;

namespace Materials.Domain.CourseVersions;

public sealed record CourseRevision(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand, DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<DictionaryCode> Tags, IReadOnlyList<ModulePlan> Modules);
