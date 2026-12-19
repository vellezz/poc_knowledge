using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Features;

/// <summary>The kind of a file as the API writes it: image, audio, attachment, video.</summary>
public static class MediaKindNames
{
    public static string Of(MediaKind kind) => kind.ToString().ToLowerInvariant();

    public static Result<MediaKind?> Parse(string? text)
    {
        if (text is null) return (MediaKind?)null;
        foreach (var kind in Enum.GetValues<MediaKind>())
        {
            if (Of(kind) == text) return (MediaKind?)kind;
        }

        return Failure.Validation(ValidationError.ForField("kind", MediaErrorCodes.InvalidValue, "Rodzaj to image, audio, attachment albo video."));
    }
}
