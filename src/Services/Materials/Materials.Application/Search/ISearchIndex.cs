using Materials.Domain.Codes;

namespace Materials.Application.Search;

public interface ISearchIndex
{
    Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct);

    Task IndexAsync(SearchDocument document, CancellationToken ct);

    Task RemoveAsync(Guid contentId, LanguageCode language, CancellationToken ct);
}
