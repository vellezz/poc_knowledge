using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;

namespace Materials.Infrastructure.Features.Reading;

internal sealed record SummaryProjection(
    Guid ContentId, string Slug, ContentType Type, Guid VersionId, LanguageCode Language, string Title, string? Summary,
    int? DurationSec, string? Level, string? AgeBand, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline)
{
    public static readonly Expression<Func<ContentVersion, Content, SummaryProjection>> Projection = (v, c) => new SummaryProjection(
        v.ContentId.Value, c.Slug.Value, c.Type, v.Id.Value, v.Language, v.Title, v.Summary, v.DurationSec,
        v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline);

    public ContentSummary ToSummary(IReadOnlyList<ReadingTagDto> tags) => new(
        ContentId, Slug, EnumText.ToText(Type), VersionId, Language.Value, Title, Summary, DurationSec, Level, AgeBand,
        tags, PublishedAt, MinAppVersion, AllowOffline);
}
