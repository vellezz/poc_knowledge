using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Features;

/// <summary>What the list and its counts are asked about, as the API takes it.</summary>
public sealed record MediaSearch(
    string? Kind = null, string? Q = null, long? SizeBytes = null, string? Language = null,
    IReadOnlyList<string>? Codes = null, IReadOnlyList<string>? UsedCodes = null, string? Label = null)
{
    private const string DefaultLanguage = "pl";

    public Result<MediaFilter> ToFilter(DateTimeOffset now)
    {
        if (!MediaKindNames.Parse(Kind).TryGetValue(out var kind, out var invalidKind)) return invalidKind;
        if (!LanguageCode.Create(Language ?? DefaultLanguage).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var words = (Q ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        MediaLabel? label = null;
        if (!string.IsNullOrWhiteSpace(Label))
        {
            if (!MediaLabel.Create(Label).TryGetValue(out var named, out var invalidLabel)) return invalidLabel;
            label = named;
        }

        return new MediaFilter(kind, words, SizeBytes, language, Codes is null ? null : Ids(Codes), Ids(UsedCodes ?? []), label, DateOnly.FromDateTime(now.UtcDateTime));
    }

    // A malformed code names no file.
    private static List<Guid> Ids(IReadOnlyList<string> codes)
    {
        List<Guid> ids = [];
        foreach (var text in codes)
        {
            if (MediaCode.TryParse(text, out var code)) ids.Add(code.Id);
        }

        return ids;
    }
}
