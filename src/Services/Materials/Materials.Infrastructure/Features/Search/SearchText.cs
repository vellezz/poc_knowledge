using Materials.Application.Features.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Features.Search;

/// <summary>Tekst zapytania wyszukiwania i podpowiedzi (wspólny warunek obu handlerów).</summary>
internal static class SearchText
{
    public const int MaxQueryLength = 200;

    /// <summary><c>q</c> po obcięciu odstępów: niepusty, najwyżej 200 znaków, z co najmniej jednym słowem.</summary>
    public static Result<string> Parse(string? q)
    {
        var text = q?.Trim() ?? string.Empty;
        return text.Length == 0 || text.Length > MaxQueryLength || Words.Split(text).Count == 0
            ? Failure.BadRequest(SearchErrors.InvalidQuery, $"Parametr q musi zawierać co najmniej jedno słowo i mieć najwyżej {MaxQueryLength} znaków.")
            : text;
    }
}
