namespace Media.Application.Tests.Fakes;

internal sealed class FakeAudioConverter : IAudioConverter
{
    public static readonly byte[] Mp4 = [7, 7, 7];

    public List<string> Inputs { get; } = [];

    public Exception? Fails { get; set; }

    public Action? Before { get; set; }

    public async Task ConvertToMp4Async(string input, Func<Stream, CancellationToken, Task> store, CancellationToken ct)
    {
        Inputs.Add(input);
        Before?.Invoke();
        await store(new MemoryStream(Mp4), ct); // a failed conversion may have stored a part
        if (Fails is not null) throw Fails;
    }
}
