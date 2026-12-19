using Mental.Bff.Clients.Media;

namespace Mental.Bff;

/// <summary>A file of a DFS share has an address relative to its service; the reader gets it as an address of this BFF, which relays the file.</summary>
public static class MediaUrls
{
    public static void MakeAbsolute(ResolveResult resolved, Uri bff)
    {
        foreach (var item in resolved.Items)
        {
            item.Url = Absolute(item.Url, bff);
            if (item.SubtitlesUrl is { } subtitles) item.SubtitlesUrl = Absolute(subtitles, bff);
        }
    }

    private static Uri Absolute(Uri url, Uri bff)
        => url.IsAbsoluteUri ? url : new Uri($"{bff.AbsoluteUri.TrimEnd('/')}/{url.OriginalString}");
}
