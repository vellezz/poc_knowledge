using System.Text.RegularExpressions;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Search;

public static partial class SearchText
{
    public const string InvalidQueryCode = "invalid_query";

    public const int MaxLength = 200;

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]")]
    private static partial Regex WordCharacter();

    public static Result<string> Create(string? q)
    {
        var text = q?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Length > MaxLength || !WordCharacter().IsMatch(text))
            return Failure.BadRequest(InvalidQueryCode, $"Parametr q musi zawierać co najmniej jedno słowo i mieć najwyżej {MaxLength} znaków.");
        return text;
    }
}
