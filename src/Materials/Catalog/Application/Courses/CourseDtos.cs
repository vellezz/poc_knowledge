using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Application.Courses;

/// <summary>Wynik udanego zapisu szkicu kursu: nowy <c>rowVersion</c> i nieaktualność (D7).</summary>
public sealed record CourseSaveResult(byte[] RowVersion, bool IsStale);

/// <summary>Utworzona wersja kursu: id, numer w linii języka i <c>rowVersion</c> do pierwszego zapisu.</summary>
public sealed record CourseVersionCreated(Guid Id, int VersionNo, byte[] RowVersion);

public sealed record CourseDetail(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseVersionSummary> Versions);

public sealed record CourseVersionSummary(
    Guid Id, string Language, int VersionNo, string State, string Title, bool IsMajorChange,
    DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, Guid? SourceVersionId, bool IsStale);

public sealed record CourseListItem(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseListVersion> Versions);

public sealed record CourseListVersion(Guid Id, string Language, int VersionNo, string State, string Title);

/// <summary>Wersja kursu dla panelu: pola, experience, tagi, moduły z lekcjami w kolejności, <c>rowVersion</c> (base64) i <c>isStale</c>.</summary>
public sealed record CourseVersionDetail(
    Guid Id, Guid CourseId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, bool IsMajorChange,
    Guid? SourceVersionId, bool IsStale, string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<CourseModuleDto> Modules)
{
    internal static CourseVersionDetail From(CourseVersion v, bool isStale) => new(
        v.Id, v.CourseId, v.Language, v.VersionNo, EnumText.ToText(v.State),
        v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
        v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
        v.SourceVersionId, isStale, Convert.ToBase64String(v.RowVersion),
        [.. v.Experiences.Select(e => e.ExperienceCode).Order(StringComparer.Ordinal)],
        [.. v.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
        [.. v.Modules.OrderBy(m => m.Order).Select(m => new CourseModuleDto(
            m.Id, m.Title, m.Order,
            [.. m.Lessons.OrderBy(l => l.Order).Select(l => new LessonDto(l.Id, l.ContentId, l.Order))]))]);
}

public sealed record CourseModuleDto(Guid Id, string Title, int Order, IReadOnlyList<LessonDto> Lessons);

public sealed record LessonDto(Guid Id, Guid ContentId, int Order);
