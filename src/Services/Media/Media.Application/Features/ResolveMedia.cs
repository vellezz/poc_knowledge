using System.Collections.Concurrent;
using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

/// <param name="WithBin">Also the files of the bin, for the editor who looks into it.</param>
public sealed record ResolveMediaQuery(IReadOnlyList<string>? Codes, string? Language, string? Purpose, bool WithBin = false) : IRequest<Result<ResolveResult>>;

public sealed record ResolveResult(IReadOnlyList<ResolvedMedia> Items, IReadOnlyList<string> Missing);

/// <summary>What is under <paramref name="Url"/>; the size of a stream is not known.</summary>
public sealed record ResolvedMedia(
    string Code, string Kind, string ContentType, long? SizeBytes, Uri Url, DateTimeOffset ExpiresAt,
    string? Alt, string? Caption, string? Transcript, Uri? SubtitlesUrl, MediaFocalPoint? FocalPoint);

internal sealed class ResolveMediaHandler(IMediaFileRepository files, IMediaStorage storage, IVideoPlatform videos, TimeProvider clock)
    : IRequestHandler<ResolveMediaQuery, Result<ResolveResult>>
{
    private const int ParallelLinks = 8;

    private static readonly TimeSpan Short = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Long = TimeSpan.FromHours(4);

    public async Task<Result<ResolveResult>> Handle(ResolveMediaQuery query, CancellationToken cancellationToken)
    {
        if (!MediaCodeList.Create(query.Codes).TryGetValue(out var codes, out var invalidCodes)) return invalidCodes;
        if (!LanguageCode.Create(query.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (ParsePurpose(query.Purpose) is not { } purpose)
            return Failure.Validation(ValidationError.ForField("purpose", MediaErrorCodes.InvalidValue, "Cel to view albo download."));

        var found = await files.FindManyAsync(codes.WellFormed, cancellationToken, query.WithBin);
        var links = await VideoLinksAsync(found, purpose, cancellationToken);
        // Where a file lives is said by its row, not by the settings, so a change of Audio:Provider leaves the older files where they are.
        var available = found.Where(f => f.Vimeo is null || links.ContainsKey(f.Id)).ToDictionary(f => f.Code.Value, StringComparer.Ordinal);
        var now = clock.GetUtcNow();
        List<ResolvedMedia> items = [];
        foreach (var code in codes.Requested)
        {
            if (!available.TryGetValue(code, out var file)) continue;
            var validFor = ValidityOf(file.Kind, purpose);
            var texts = file.Texts.FirstOrDefault(t => t.Language == language);
            var link = links.GetValueOrDefault(file.Id) ?? new VideoLink(
                await storage.GetTemporaryUrlAsync(file.StorageKey, validFor, purpose, cancellationToken), file.ContentType.Value, file.SizeBytes, now.Add(validFor));
            var subtitlesUrl = texts?.SubtitlesStorageKey is { } subtitles
                ? await storage.GetTemporaryUrlAsync(subtitles, validFor, purpose, cancellationToken)
                : null;
            items.Add(new ResolvedMedia(code, MediaKindNames.Of(file.Kind), link.ContentType, link.SizeBytes, link.Url, link.ExpiresAt,
                texts?.Alt, texts?.Caption, texts?.Transcript, subtitlesUrl, MediaFocalPoint.Of(file)));
        }

        return new ResolveResult(items, codes.MissingFrom(available.Values));
    }

    // A file that is not ready or that Vimeo gives no link for has none here, and the reader finds it in missing.
    private async Task<IReadOnlyDictionary<Guid, VideoLink>> VideoLinksAsync(IReadOnlyList<MediaFile> found, UrlPurpose purpose, CancellationToken ct)
    {
        var links = new ConcurrentDictionary<Guid, VideoLink>();
        var limits = new ParallelOptions { MaxDegreeOfParallelism = ParallelLinks, CancellationToken = ct };
        await Parallel.ForEachAsync(found.Where(f => f is { IsReady: true, Vimeo.VideoId: not null }), limits, async (file, token) =>
        {
            if (await videos.GetLinkAsync(file.Vimeo!.VideoId!, LinkKindOf(file.Kind, purpose), token) is { } link) links[file.Id] = link;
        });
        return links;
    }

    private static VideoLinkKind LinkKindOf(MediaKind kind, UrlPurpose purpose)
    {
        if (purpose == UrlPurpose.View) return VideoLinkKind.Stream;
        return kind == MediaKind.Audio ? VideoLinkKind.SmallestFile : VideoLinkKind.File;
    }

    // A download is the offline package: every file needs time to arrive. To view, a long recording needs time to play.
    private static TimeSpan ValidityOf(MediaKind kind, UrlPurpose purpose)
        => purpose == UrlPurpose.Download || kind is MediaKind.Audio or MediaKind.Video ? Long : Short;

    private static UrlPurpose? ParsePurpose(string? text) => text switch
    {
        "view" => UrlPurpose.View,
        "download" => UrlPurpose.Download,
        _ => null,
    };
}
