using System.Diagnostics;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Media.Infrastructure.Conversion;
using Microsoft.Extensions.Options;

namespace Media.IntegrationTests.Conversion;

/// <summary>The ffmpeg of the worker's image: its stage is built here and the converter runs the program inside the container.</summary>
public sealed class FfmpegFixture : IAsyncLifetime
{
    private const string Image = "media-worker-ffmpeg:tests";

    private IContainer? _container;

    public async ValueTask InitializeAsync()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Materials.sln"))) root = root.Parent!;
        var worker = Path.Combine(root.FullName, "src", "Services", "Media", "Media.Worker");
        var (exitCode, output) = await DockerAsync("build", "--target", "ffmpeg", "-t", Image, "-f", Path.Combine(worker, "Dockerfile"), worker);
        if (exitCode != 0) throw new InvalidOperationException($"docker build: {output}");

        _container = new ContainerBuilder(Image).WithEntrypoint("sleep", "infinity").Build();
        await _container.StartAsync();
        await RunAsync("ffmpeg", "-v", "error", "-f", "lavfi", "-i", "sine=frequency=440:duration=3", "-y", "/tmp/a.mp3");
        await RunAsync("ffmpeg", "-v", "error", "-i", "/tmp/a.mp3", "-c:a", "aac", "-y", "/tmp/a.m4a"); // moov at the end, as ffmpeg writes it by default
        await RunAsync("ffmpeg", "-v", "error", "-i", "/tmp/a.mp3", "-y", "/tmp/a.wav");
        await RunAsync("ffmpeg", "-v", "error", "-f", "lavfi", "-i", "sine=frequency=440:duration=36000", "-c:a", "pcm_u8", "-y", "/tmp/long.wav");
        await RunAsync("ffmpeg", "-v", "error", "-f", "lavfi", "-i", "sine=frequency=440:duration=600", "-y", "/tmp/ten-minutes.mp3");
        await RunAsync("sh", "-c", "head -c 5000 /dev/urandom > /tmp/broken.mp3");
        await RunAsync("sh", "-c", "printf '#EXTM3U\\n#EXT-X-TARGETDURATION:3\\n#EXTINF:3,\\n/tmp/a.mp3\\n#EXT-X-ENDLIST\\n' > /tmp/playlist.mp3");
    }

    public FfmpegAudioConverter CreateConverter() => new InContainer(_container!.Id);

    /// <summary>Codecs of the streams, the length in seconds and what a player complains about, as ffmpeg sees them.</summary>
    public async Task<(string[] Codecs, double Seconds, string Errors)> ProbeAsync(byte[] mp4)
    {
        await _container!.CopyAsync(mp4, "/tmp/out.mp4");
        var codecs = await RunAsync("ffprobe", "-v", "error", "-show_entries", "stream=codec_name", "-of", "csv=p=0", "/tmp/out.mp4");
        var packets = await RunAsync("ffprobe", "-v", "error", "-select_streams", "a", "-show_entries", "packet=pts_time", "-of", "csv=p=0", "/tmp/out.mp4");
        var errors = await RunAsync("sh", "-c", "ffmpeg -v error -i /tmp/out.mp4 -f null - 2>&1 | head -n 3");
        return (Lines(codecs), double.Parse(Lines(packets)[^1].TrimEnd(','), System.Globalization.CultureInfo.InvariantCulture), errors);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task<string> RunAsync(params string[] command)
    {
        var result = await _container!.ExecAsync(command);
        if (result.ExitCode != 0) throw new InvalidOperationException($"{string.Join(' ', command)}: {result.Stderr}");
        return result.Stdout;
    }

    private static async Task<(int ExitCode, string Output)> DockerAsync(params string[] arguments)
    {
        using var docker = Process.Start(new ProcessStartInfo("docker", arguments) { RedirectStandardError = true, RedirectStandardOutput = true })!;
        var output = await Task.WhenAll(docker.StandardOutput.ReadToEndAsync(), docker.StandardError.ReadToEndAsync());
        await docker.WaitForExitAsync();
        return (docker.ExitCode, string.Concat(output));
    }

    private sealed class InContainer(string container) : FfmpegAudioConverter(Options.Create(new FfmpegOptions()))
    {
        protected override ProcessStartInfo Command(string input)
        {
            var command = base.Command(input);
            var arguments = new[] { "exec", container, command.FileName }.Concat(command.ArgumentList);
            return new ProcessStartInfo("docker", arguments) { RedirectStandardError = true, RedirectStandardOutput = true };
        }
    }
}
