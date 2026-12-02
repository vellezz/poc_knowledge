using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>Kolumny streszczenia kursu czytane z opublikowanej wersji (bez tagów i liczby lekcji, które dochodzą osobno).</summary>
internal sealed record CourseSummaryProjection(
    Guid CourseId, string Slug, Guid VersionId, LanguageCode Language, string Title, string? Summary, int? DurationSec,
    string? Level, string? AgeBand, DateTimeOffset PublishedAt)
{
    /// <summary>Wynik złączenia wersji z jej kursem (<c>CourseId</c> = <c>Id</c>).</summary>
    public static readonly Expression<Func<CourseVersionRow, CourseRow, CourseSummaryProjection>> Projection = (v, c) => new CourseSummaryProjection(
        v.CourseId, c.Slug, v.Id, v.Language, v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.PublishedAt!.Value);

    public CourseSummary ToSummary(IReadOnlyList<TagDto> tags, int lessonCount) => new(
        CourseId, Slug, VersionId, Language.Value, Title, Summary, DurationSec, Level, AgeBand, tags, PublishedAt, lessonCount);
}
