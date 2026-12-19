namespace Media.Application.Tests.Fakes;

internal sealed class FakeVideoPlatform : IVideoPlatform
{
    public static readonly DateTimeOffset LinkExpiry = FakeClock.T0.AddHours(6);

    private int _created;

    public bool Enabled { get; set; } = true;

    public List<(MediaCode Code, string Title, long SizeBytes)> Created { get; } = [];

    /// <summary>Videos that exist now, with the bytes sent to them.</summary>
    public Dictionary<string, byte[]> Videos { get; } = [];

    public List<(string VideoId, VideoLinkKind Kind)> LinkRequests { get; } = [];

    public VideoStatus Status { get; set; } = VideoStatus.Processing;

    public bool GivesLinks { get; set; } = true;

    /// <summary>Thrown by every call but the ones for links.</summary>
    public Exception? Fails { get; set; }

    public Func<Task>? BeforeUpload { get; set; }

    public Task<VideoUpload> CreateAsync(MediaCode code, string title, long sizeBytes, CancellationToken ct)
    {
        if (Fails is not null) throw Fails;
        Created.Add((code, title, sizeBytes));
        var id = $"v{++_created}";
        Videos[id] = [];
        return Task.FromResult(new VideoUpload(id, new Uri($"https://tus.test/{id}")));
    }

    public async Task UploadAsync(Uri uploadUrl, Stream content, long sizeBytes, CancellationToken ct)
    {
        if (BeforeUpload is not null) await BeforeUpload();
        if (Fails is not null) throw Fails;
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        Videos[uploadUrl.AbsolutePath.Trim('/')] = buffer.ToArray();
    }

    public Task<VideoStatus> GetStatusAsync(string videoId, CancellationToken ct)
        => Fails is not null ? throw Fails : Task.FromResult(Status);

    public Task<VideoLink?> GetLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct)
    {
        lock (LinkRequests) LinkRequests.Add((videoId, kind));
        if (!GivesLinks) return Task.FromResult<VideoLink?>(null);
        return Task.FromResult<VideoLink?>(kind == VideoLinkKind.Stream
            ? new VideoLink(new Uri($"https://vimeo.test/{videoId}.m3u8"), "application/vnd.apple.mpegurl", null, LinkExpiry)
            : new VideoLink(new Uri($"https://vimeo.test/{videoId}-{kind}.mp4"), "video/mp4", 77, LinkExpiry));
    }

    public Task DeleteAsync(string videoId, CancellationToken ct)
    {
        if (Fails is not null) throw Fails;
        Videos.Remove(videoId);
        return Task.CompletedTask;
    }
}
