using Media.Application.Ports;

namespace Media.IntegrationTests.Conversion;

public sealed class FfmpegAudioConverterTests(FfmpegFixture ffmpeg) : IClassFixture<FfmpegFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/tmp/a.mp3", 3)]
    [InlineData("/tmp/a.m4a", 3)]
    [InlineData("/tmp/a.wav", 3)]
    [InlineData("/tmp/ten-minutes.mp3", 600)] // one fragment of so long a sound would be broken
    public async Task Audio_becomes_an_mp4_with_a_picture_and_the_whole_sound(string input, int length)
    {
        using var mp4 = new MemoryStream();

        await ffmpeg.CreateConverter().ConvertToMp4Async(input, (stream, ct) => stream.CopyToAsync(mp4, ct), Ct);

        var (codecs, seconds, errors) = await ffmpeg.ProbeAsync(mp4.ToArray());
        codecs.Should().BeEquivalentTo("h264", "aac");
        seconds.Should().BeApproximately(length, 0.5);
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/tmp/broken.mp3")]
    [InlineData("/tmp/nie-ma-takiego.mp3")]
    [InlineData("/tmp/playlist.mp3")] // a playlist called mp3 would make ffmpeg open whatever it names
    public async Task A_file_that_is_not_audio_is_a_conversion_error_without_its_address(string input)
    {
        var error = (await FluentActions.Awaiting(() => ffmpeg.CreateConverter().ConvertToMp4Async(input, (stream, ct) => stream.CopyToAsync(Stream.Null, ct), Ct))
            .Should().ThrowAsync<AudioConversionException>()).Which;

        error.Message.Should().NotContain(input);
    }

    [Fact]
    public async Task A_cancelled_conversion_ends_at_once()
    {
        using var cancelled = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        var conversion = ffmpeg.CreateConverter().ConvertToMp4Async("/tmp/long.wav", (stream, ct) => stream.CopyToAsync(Stream.Null, ct), cancelled.Token);

        await FluentActions.Awaiting(() => conversion.WaitAsync(TimeSpan.FromSeconds(20), Ct)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task A_storage_that_fails_stops_the_conversion_with_its_own_error()
    {
        await FluentActions.Awaiting(() => ffmpeg.CreateConverter().ConvertToMp4Async("/tmp/long.wav", (_, _) => throw new IOException("magazyn"), Ct)
            .WaitAsync(TimeSpan.FromSeconds(20), Ct)).Should().ThrowAsync<IOException>().WithMessage("magazyn");
    }
}
