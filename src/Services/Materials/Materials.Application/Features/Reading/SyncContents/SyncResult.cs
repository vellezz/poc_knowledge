namespace Materials.Application.Features.Reading.SyncContents;

public sealed record SyncResult(
    IReadOnlyList<ContentSummary> Changed, IReadOnlyList<Guid> Removed,
    IReadOnlyList<CourseSummary> ChangedCourses, IReadOnlyList<Guid> RemovedCourses, string Next);
