using Materials.Application.Common;
using Materials.Application.Features.Search;
using Materials.Application.Features.Search.SearchContents;
using Materials.Application.Paging;
using Materials.Infrastructure.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Search.SearchContents;

internal sealed class SearchContentsHandler(ISearchIndex index, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SearchContentsQuery, Result<Page<SearchItem>>>
{
    public async Task<Result<Page<SearchItem>>> Handle(SearchContentsQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!SearchText.Create(query.Q).TryGetValue(out var text, out var invalidText)) return invalidText;
        if (!QueryParameter.OptionalEnum<ContentType>(query.Type, "type").TryGetValue(out var type, out var invalidType)) return invalidType;
        if (!QueryParameter.Optional(query.Tag, "tag", DictionaryCode.Create).TryGetValue(out var tag, out var invalidTag)) return invalidTag;
        if (!PageRequest<SearchPosition>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        if (page.After is { IsInRange: false }) return PagingErrors.InvalidCursor;

        var result = await index.SearchAsync(new SearchCriteria(text, reader.Language, reader.Experience,
            type, tag, query.Level, query.AgeBand, page.Limit, page.After?.Offset ?? 0, SuggestOnly: false), cancellationToken);
        var found = await summaries.ByIdsAsync([.. result.Hits.Select(h => h.ContentId)], reader, cancellationToken);
        var items = result.Hits
            .Where(h => found.ContainsKey(h.ContentId))
            .Select(h => new SearchItem(found[h.ContentId], h.Snippet))
            .ToList();
        var next = result.NextOffset is { } nextOffset ? Cursor.Encode(new SearchPosition(nextOffset)) : null;
        return new Page<SearchItem>(items, next);
    }
}
