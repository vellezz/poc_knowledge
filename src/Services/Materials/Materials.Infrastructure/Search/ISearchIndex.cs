using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search;

public interface ISearchIndex
{
    Task<SearchResult> SearchAsync(SearchCriteria query, CancellationToken ct);

    Task IndexAsync(SearchDocument document, CancellationToken ct);

    Task RemoveAsync(Guid contentId, LanguageCode language, CancellationToken ct);
}
