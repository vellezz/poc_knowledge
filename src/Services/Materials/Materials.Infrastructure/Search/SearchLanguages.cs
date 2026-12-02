using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Infrastructure.Search.Indexing;

namespace Materials.Infrastructure.Search;

internal static class SearchLanguages
{
    public static async Task<Failure?> FailureAsync(SearchSourceService source, LanguageCode? language, CancellationToken ct)
        => language is not { } code || !await source.LanguageExistsAsync(code, ct) ? RequestCodeErrors.InvalidLanguage(language) : null;
}
