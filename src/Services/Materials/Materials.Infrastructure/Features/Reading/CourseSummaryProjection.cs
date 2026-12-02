using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Infrastructure.Features.Reading;

internal sealed record CourseSummaryProjection(
    Guid CourseId, string Slug, Guid VersionId, LanguageCode Language, string Title, string? Summary, int? DurationSec,
    string? Level, string? AgeBand, DateTimeOffset PublishedAt)
{
    public static readonly Expression<Func<CourseVersion, Course, CourseSummaryProjection>> Projection = (v, c) => new CourseSummaryProjection(
        v.CourseId.Value, c.Slug.Value, v.Id.Value, v.Language, v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.PublishedAt!.Value);

    public CourseSummary ToSummary(IReadOnlyList<ReadingTagDto> tags, int lessonCount) => new(
        CourseId, Slug, VersionId, Language.Value, Title, Summary, DurationSec, Level, AgeBand, tags, PublishedAt, lessonCount);
}
