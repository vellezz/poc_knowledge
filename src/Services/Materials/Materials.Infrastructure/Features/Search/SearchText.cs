using Materials.Application.Features.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Features.Search;

internal static class SearchText
{
    public const int MaxQueryLength = 200;

    public static Result<string> Parse(string? q)
    {
        var text = q?.Trim() ?? string.Empty;
        return text.Length == 0 || text.Length > MaxQueryLength || Words.Split(text).Count == 0
            ? Failure.BadRequest(SearchErrors.InvalidQuery, $"Parametr q musi zawierać co najmniej jedno słowo i mieć najwyżej {MaxQueryLength} znaków.")
            : text;
    }
}
