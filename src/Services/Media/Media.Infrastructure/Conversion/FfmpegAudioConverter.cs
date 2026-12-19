using System.Diagnostics;
using System.Text;
using Media.Application.Ports;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Conversion;

public class FfmpegAudioConverter(IOptions<FfmpegOptions> options) : IAudioConverter
{
    private const int ErrorMaxLength = 4096;

    // The type of a file is only declared by whoever uploads it. A playlist called mp3 would make ffmpeg open any address or local file it names,
    // so only the containers of the audio the registry accepts are read.
    private const string AllowedFormats = "mp3,mov,aac,ogg,wav";

    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(5);

    public async Task ConvertToMp4Async(string input, Func<Stream, CancellationToken, Task> store, CancellationToken ct)
    {
        using var ffmpeg = Process.Start(Command(input)) ?? throw new AudioConversionException("Nie udało się uruchomić ffmpeg.");
        var errors = ReadTailAsync(ffmpeg.StandardError);
        try
        {
            try
            {
                await store(ffmpeg.StandardOutput.BaseStream, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested && HasFailed(ffmpeg))
            {
                // A storage may refuse the empty output of a failed conversion; the conversion is the cause.
            }

            await ffmpeg.WaitForExitAsync(ct);
        }
        finally
        {
            if (!ffmpeg.HasExited) ffmpeg.Kill(entireProcessTree: true);
        }

        if (ffmpeg.ExitCode != 0)
            throw new AudioConversionException($"ffmpeg zakończył się kodem {ffmpeg.ExitCode}: {(await errors).Replace(input, "{plik}", StringComparison.Ordinal)}");
    }

    protected virtual ProcessStartInfo Command(string input)
    {
        var value = options.Value;
        // Without -bf 0 the frames wait for each other and the sound starts two seconds late.
        // A key frame begins a fragment of the MP4; without one every ten seconds a fragment grows until players cannot read it.
        string[] arguments =
        [
            "-nostdin", "-v", "error",
            "-format_whitelist", AllowedFormats, "-i", input,
            "-f", "lavfi", "-i", $"color=c=black:s={value.VideoSize}:r={value.FrameRate}",
            "-map", "1:v", "-map", "0:a:0", "-shortest",
            "-c:v", "libx264", "-tune", "stillimage", "-bf", "0", "-pix_fmt", "yuv420p",
            "-force_key_frames", "expr:gte(t,n_forced*10)",
            "-c:a", "aac", "-b:a", value.AudioBitrate,
            "-movflags", "frag_keyframe+empty_moov+default_base_moof", "-f", "mp4", "pipe:1",
        ];
        return new ProcessStartInfo(value.Path, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
    }

    private static bool HasFailed(Process ffmpeg) => ffmpeg.WaitForExit(ExitGrace) && ffmpeg.ExitCode != 0;

    // Read all the time, or a full pipe would stop ffmpeg; only the end is kept.
    private static async Task<string> ReadTailAsync(StreamReader reader)
    {
        var tail = new StringBuilder();
        var buffer = new char[1024];
        int read;
        while ((read = await reader.ReadAsync(buffer)) > 0)
        {
            tail.Append(buffer, 0, read);
            if (tail.Length > ErrorMaxLength) tail.Remove(0, tail.Length - ErrorMaxLength);
        }

        return tail.ToString().Trim();
    }
}
