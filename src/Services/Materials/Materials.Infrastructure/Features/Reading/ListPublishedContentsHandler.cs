using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.ListPublishedContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Materiały widoczne dla czytelnika (<see cref="Visibility.VisibleContentVersions"/>) z filtrami typu, tagu, poziomu
/// i grupy wiekowej, od najnowszych albo po tytule, stronicowane kursorem. Strona to stała liczba zapytań.
/// </summary>
internal sealed class ListPublishedContentsHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<ListPublishedContents, Result<Page<ContentSummary>>>
{
    public async Task<Result<Page<ContentSummary>>> Handle(ListPublishedContents query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var filter = query.Query;
        ContentType? type = null;
        if (filter.Type is not null)
        {
            if (!EnumText.TryParse<ContentType>(filter.Type, out var parsed))
                return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr type to article, lesson, audio albo video.");
            type = parsed;
        }

        if (!ReaderListing.Parse(filter.Sort, filter.Cursor, filter.Limit).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var versions = db.VisibleContentVersions(reader);
        if (type is { } t)
        {
            versions = from v in versions
                       join c in db.Contents on v.ContentId equals c.Id
                       where c.Type == t
                       select v;
        }

        if (filter.Tag is { } tag) versions = versions.Where(v => db.ContentVersionTags.Any(x => x.VersionId == v.Id && x.TagCode == tag));
        if (filter.Level is { } level) versions = versions.Where(v => v.Level == level);
        if (filter.AgeBand is { } ageBand) versions = versions.Where(v => v.AgeBand == ageBand);
        return await summaries.PageAsync(versions, page, reader, cancellationToken);
    }
}
