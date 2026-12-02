using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

internal sealed record CourseSummaryProjection(
    Guid CourseId, string Slug, Guid VersionId, LanguageCode Language, string Title, string? Summary, int? DurationSec,
    string? Level, string? AgeBand, DateTimeOffset PublishedAt)
{
    public static readonly Expression<Func<CourseVersionRow, CourseRow, CourseSummaryProjection>> Projection = (v, c) => new CourseSummaryProjection(
        v.CourseId, c.Slug, v.Id, v.Language, v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.PublishedAt!.Value);

    public CourseSummary ToSummary(IReadOnlyList<ReadingTagDto> tags, int lessonCount) => new(
        CourseId, Slug, VersionId, Language.Value, Title, Summary, DurationSec, Level, AgeBand, tags, PublishedAt, lessonCount);
}
