using Materials.Application.Common;
using Materials.Infrastructure.Search.Indexing;
using Materials.Domain.BuildingBlocks;

namespace Materials.Infrastructure.Search;

/// <summary>Język wyszukiwania i przebudowy: kod w formacie słownika, który słownik języków zna.</summary>
internal static class SearchLanguages
{
    public static async Task<Failure?> FailureAsync(SearchSourceService source, string? language, CancellationToken ct)
        => string.IsNullOrEmpty(language) || language.Length > 10 || !language.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
           || !await source.LanguageExistsAsync(language, ct)
            ? Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{language}' nie istnieje w słowniku języków.")
            : null;
}
