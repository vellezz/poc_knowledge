namespace Media.Application;

/// <summary>Where the audio of a deployment lives: in the storage of the files, or in Vimeo like the videos.</summary>
public enum AudioProvider
{
    Storage,

    Vimeo,
}

public sealed record MediaSettings(AudioProvider AudioProvider, long MaxVideoBytes);
