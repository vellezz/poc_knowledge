using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>Kolumny streszczenia materiału czytane z opublikowanej wersji (bez tagów, które dochodzą osobnym zapytaniem).</summary>
internal sealed record SummaryProjection(
    Guid ContentId, string Slug, ContentType Type, Guid VersionId, LanguageCode Language, string Title, string? Summary,
    int? DurationSec, string? Level, string? AgeBand, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline)
{
    /// <summary>Wynik złączenia wersji z jej materiałem (<c>ContentId</c> = <c>Id</c>).</summary>
    public static readonly Expression<Func<ContentVersionRow, ContentRow, SummaryProjection>> Projection = (v, c) => new SummaryProjection(
        v.ContentId, c.Slug, c.Type, v.Id, v.Language, v.Title, v.Summary, v.DurationSec,
        v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline);

    public ContentSummary ToSummary(IReadOnlyList<TagDto> tags) => new(
        ContentId, Slug, EnumText.ToText(Type), VersionId, Language.Value, Title, Summary, DurationSec, Level, AgeBand,
        tags, PublishedAt, MinAppVersion, AllowOffline);
}
