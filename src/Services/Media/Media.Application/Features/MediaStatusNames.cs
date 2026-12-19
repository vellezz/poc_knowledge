using Media.Domain;

namespace Media.Application.Features;

/// <summary>The status of a file as the API writes it: ready when a reader can get it, otherwise its state in Vimeo.</summary>
public static class MediaStatusNames
{
    public const string Ready = "ready";

    public static string Of(MediaFile file) => file.Vimeo is { } vimeo ? vimeo.State.ToString().ToLowerInvariant() : Ready;
}
