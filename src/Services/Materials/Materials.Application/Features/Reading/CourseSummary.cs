namespace Materials.Application.Features.Reading;

public sealed record CourseSummary(Guid Id, Guid CourseVersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<ReadingTagDto> Tags, DateTimeOffset PublishedAt, int LessonCount);
