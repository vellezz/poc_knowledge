using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features;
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

internal sealed class SearchContentsHandler(ISearchIndex index, ReaderDictionary dictionary, ContentSummaryReader contents, CourseSummaryReader courses)
    : IRequestHandler<SearchContentsQuery, Result<Page<SearchItem>>>
{
    public async Task<Result<Page<SearchItem>>> Handle(SearchContentsQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!SearchText.Create(query.Q).TryGetValue(out var text, out var invalidText)) return invalidText;
        if (!QueryParameter.OptionalEnum<SubjectKind>(query.Kind, "kind").TryGetValue(out var kind, out var invalidKind)) return invalidKind;
        if (!QueryParameter.OptionalEnum<ContentType>(query.Type, "type").TryGetValue(out var type, out var invalidType)) return invalidType;
        if (!QueryParameter.Optional(query.Tag, "tag", DictionaryCode.Create).TryGetValue(out var tag, out var invalidTag)) return invalidTag;
        if (!PageRequest<SearchPosition>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        if (page.After is { IsInRange: false }) return PagingErrors.InvalidCursor;

        var result = await index.SearchAsync(new SearchCriteria(text, reader.Language, reader.Experience,
            kind, type, tag, query.Level, query.AgeBand, page.Limit, page.After?.Offset ?? 0, SuggestOnly: false), cancellationToken);
        var foundContents = await contents.ByIdsAsync([.. result.Hits.Where(h => h.Kind == SubjectKind.Content).Select(h => h.Id)], reader, cancellationToken);
        var foundCourses = await courses.ByIdsAsync([.. result.Hits.Where(h => h.Kind == SubjectKind.Course).Select(h => h.Id)], reader, cancellationToken);
        // The index may be behind the catalog: a hit that is no longer visible has no summary and is left out.
        var items = result.Hits
            .Where(h => foundContents.ContainsKey(h.Id) || foundCourses.ContainsKey(h.Id))
            .Select(h => new SearchItem(EnumText.ToText(h.Kind), foundContents.GetValueOrDefault(h.Id), foundCourses.GetValueOrDefault(h.Id), h.Snippet))
            .ToList();
        var next = result.NextOffset is { } nextOffset ? Cursor.Encode(new SearchPosition(nextOffset)) : null;
        return new Page<SearchItem>(items, next);
    }
}
