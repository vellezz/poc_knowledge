namespace Media.Application.Ports;

public interface IAudioConverter
{
    /// <summary>
    /// Makes an MP4 with a still picture of the audio at <paramref name="input"/> (a path or an address) and hands it to <paramref name="store"/>
    /// while it is being made. An <see cref="AudioConversionException"/> may come after a part, or all of it, has been stored.
    /// </summary>
    Task ConvertToMp4Async(string input, Func<Stream, CancellationToken, Task> store, CancellationToken ct);
}

public sealed class AudioConversionException(string message) : Exception(message);
