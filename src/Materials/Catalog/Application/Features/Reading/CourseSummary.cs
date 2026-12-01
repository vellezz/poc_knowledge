namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Kurs na liście; <see cref="LessonCount"/> liczy tylko lekcje widoczne dla czytelnika.</summary>
public sealed record CourseSummary(Guid Id, string Slug, Guid CourseVersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<TagDto> Tags, DateTimeOffset PublishedAt, int LessonCount);
