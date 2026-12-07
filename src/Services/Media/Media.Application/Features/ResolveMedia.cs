using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record ResolveMediaQuery(IReadOnlyList<string>? Codes, string? Language, string? Purpose) : IRequest<Result<ResolveResult>>;

public sealed record ResolveResult(IReadOnlyList<ResolvedMedia> Items, IReadOnlyList<string> Missing);

public sealed record ResolvedMedia(
    string Code, string Kind, string ContentType, long SizeBytes, Uri Url, DateTimeOffset ExpiresAt,
    string? Alt, string? Caption, string? Transcript, Uri? SubtitlesUrl);

internal sealed class ResolveMediaHandler(IMediaFileRepository files, IMediaStorage storage, TimeProvider clock)
    : IRequestHandler<ResolveMediaQuery, Result<ResolveResult>>
{
    private static readonly TimeSpan Short = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Long = TimeSpan.FromHours(4);

    public async Task<Result<ResolveResult>> Handle(ResolveMediaQuery query, CancellationToken cancellationToken)
    {
        if (!MediaCodeList.Create(query.Codes).TryGetValue(out var codes, out var invalidCodes)) return invalidCodes;
        if (!LanguageCode.Create(query.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (ParsePurpose(query.Purpose) is not { } purpose)
            return Failure.Validation(ValidationError.ForField("purpose", MediaErrorCodes.InvalidValue, "Cel to view albo download."));

        var found = await files.FindManyAsync(codes.WellFormed, cancellationToken);
        var byCode = found.ToDictionary(f => f.Code.Value, StringComparer.Ordinal);
        var now = clock.GetUtcNow();
        List<ResolvedMedia> items = [];
        foreach (var code in codes.Requested)
        {
            if (!byCode.TryGetValue(code, out var file)) continue;
            var validFor = ValidityOf(file.Kind, purpose);
            var texts = file.Texts.FirstOrDefault(t => t.Language == language);
            var url = await storage.GetTemporaryUrlAsync(file.StorageKey, validFor, purpose, cancellationToken);
            var subtitlesUrl = texts?.SubtitlesStorageKey is { } subtitles
                ? await storage.GetTemporaryUrlAsync(subtitles, validFor, purpose, cancellationToken)
                : null;
            items.Add(new ResolvedMedia(code, MediaKindNames.Of(file.Kind), file.ContentType.Value, file.SizeBytes, url, now.Add(validFor),
                texts?.Alt, texts?.Caption, texts?.Transcript, subtitlesUrl));
        }

        return new ResolveResult(items, codes.MissingFrom(found));
    }

    // A download is the offline package: every file needs time to arrive. To view, a long recording needs time to play.
    private static TimeSpan ValidityOf(MediaKind kind, UrlPurpose purpose)
        => purpose == UrlPurpose.Download || kind == MediaKind.Audio ? Long : Short;

    private static UrlPurpose? ParsePurpose(string? text) => text switch
    {
        "view" => UrlPurpose.View,
        "download" => UrlPurpose.Download,
        _ => null,
    };
}
