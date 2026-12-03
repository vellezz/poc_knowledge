using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.ListPublishedContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;

namespace Materials.Infrastructure.Features.Reading.ListPublishedContents;

internal sealed class ListPublishedContentsHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<ListPublishedContentsQuery, Result<Page<ContentSummary>>>
{
    public async Task<Result<Page<ContentSummary>>> Handle(ListPublishedContentsQuery query, CancellationToken cancellationToken)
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

        if (filter.Tag is not null)
        {
            if (!DictionaryCode.Create(filter.Tag).TryGetValue(out var tag, out _)) return new Page<ContentSummary>([], null);
            versions = versions.Where(v => v.Tags.Any(x => x.Code == tag));
        }

        if (filter.Level is { } level) versions = versions.Where(v => v.Level == level);
        if (filter.AgeBand is { } ageBand) versions = versions.Where(v => v.AgeBand == ageBand);
        return await summaries.PageAsync(versions, page, reader, cancellationToken);
    }
}
