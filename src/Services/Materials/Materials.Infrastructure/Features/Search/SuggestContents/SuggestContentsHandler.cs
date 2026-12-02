using Materials.Application.Features.Search.SuggestContents;
using Materials.Application.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;
using SuggestContentsQuery = Materials.Application.Features.Search.SuggestContents.SuggestContents;

namespace Materials.Infrastructure.Features.Search.SuggestContents;

internal sealed class SuggestContentsHandler(ISearchIndex index, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SuggestContentsQuery, Result<IReadOnlyList<Suggestion>>>
{
    public const int SuggestLimit = 5;

    public async Task<Result<IReadOnlyList<Suggestion>>> Handle(SuggestContentsQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!SearchText.Parse(query.Q).TryGetValue(out var text, out var invalidText)) return invalidText;
        var result = await index.SearchAsync(new SearchQuery(text, reader.Language, reader.Experience,
            null, null, null, null, SuggestLimit, 0, SuggestOnly: true), cancellationToken);
        var found = await summaries.ByIdsAsync([.. result.Hits.Select(h => h.ContentId)], reader, cancellationToken);
        return result.Hits
            .Where(h => found.ContainsKey(h.ContentId))
            .Select(h => new Suggestion(found[h.ContentId].Slug, found[h.ContentId].Title))
            .ToList();
    }
}
