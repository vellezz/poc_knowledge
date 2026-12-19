namespace Media.Domain;

/// <summary>The video a file has, or is about to have, in Vimeo.</summary>
public sealed class VimeoAsset
{
    private VimeoAsset()
    {
    }

    internal VimeoAsset(string? videoId, VimeoState state, DateTimeOffset nextCheckAt)
    {
        VideoId = videoId;
        State = state;
        NextCheckAt = nextCheckAt;
    }

    public string? VideoId { get; private set; }

    public VimeoState State { get; private set; }

    /// <summary>Failed attempts of the conversion so far.</summary>
    public int Attempts { get; private set; }

    /// <summary>When the worker looks at the file next; null when there is nothing left to do.</summary>
    public DateTimeOffset? NextCheckAt { get; private set; }

    internal void Started(string videoId) => VideoId = videoId;

    internal void Processing(DateTimeOffset nextCheckAt)
    {
        State = VimeoState.Processing;
        NextCheckAt = nextCheckAt;
    }

    internal void Finish(VimeoState state)
    {
        State = state;
        NextCheckAt = null;
    }

    internal void RetryAt(DateTimeOffset nextCheckAt, bool countsAsAttempt)
    {
        NextCheckAt = nextCheckAt;
        if (countsAsAttempt) Attempts++;
    }
}
