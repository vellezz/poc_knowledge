using Media.Application;

namespace Media.Infrastructure.Vimeo;

public sealed class AudioOptions
{
    public const string Section = "Audio";

    public AudioProvider Provider { get; set; } = AudioProvider.Storage;
}
