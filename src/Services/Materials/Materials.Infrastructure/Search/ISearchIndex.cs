using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search;

public interface ISearchIndex
{
    Task<SearchResult> SearchAsync(SearchCriteria query, CancellationToken ct);

    Task IndexAsync(SearchDocument document, CancellationToken ct);

    Task RemoveAsync(Guid id, LanguageCode language, CancellationToken ct);
}
