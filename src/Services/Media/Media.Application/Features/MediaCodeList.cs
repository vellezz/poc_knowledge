using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Features;

/// <summary>The codes asked about in one request, without repeats, in the order given; a malformed code cannot name a file.</summary>
public sealed record MediaCodeList(IReadOnlyList<string> Requested, IReadOnlyList<MediaCode> WellFormed)
{
    public const int MaxCount = 500;

    public static Result<MediaCodeList> Create(IReadOnlyList<string>? codes)
    {
        var requested = (codes ?? []).Distinct(StringComparer.Ordinal).ToList();
        if (requested.Count > MaxCount)
            return Failure.Validation(ValidationError.ForField("codes", MediaErrorCodes.InvalidValue, $"Najwyżej {MaxCount} kodów w jednym żądaniu."));

        List<MediaCode> wellFormed = [];
        foreach (var text in requested)
        {
            if (MediaCode.TryParse(text, out var code)) wellFormed.Add(code);
        }

        return new MediaCodeList(requested, wellFormed);
    }

    public IReadOnlyList<string> MissingFrom(IEnumerable<MediaFile> found)
    {
        var codes = found.Select(f => f.Code.Value).ToHashSet(StringComparer.Ordinal);
        return Requested.Where(code => !codes.Contains(code)).ToList();
    }
}
