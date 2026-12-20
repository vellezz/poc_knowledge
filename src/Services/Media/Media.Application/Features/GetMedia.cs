using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record GetMediaQuery(string Code) : IRequest<Result<MediaDetail>>;

public sealed record MediaDetail(
    string Code, string Kind, string ContentType, long SizeBytes, string OriginalFileName, DateTimeOffset CreatedAt, string CreatedBy,
    string Status, IReadOnlyList<MediaTextsDto> Texts, IReadOnlyList<string> Labels, string? Author, string? Source, string? License,
    DateOnly? RightsExpireOn, MediaFocalPoint? FocalPoint, int? DurationSeconds, IReadOnlyList<MediaVersionDto> Versions);

public sealed record MediaFocalPoint(double X, double Y)
{
    public static MediaFocalPoint? Of(MediaFile file) => file is { FocalX: { } x, FocalY: { } y } ? new MediaFocalPoint(x, y) : null;
}

/// <summary>What the file was before a replacement.</summary>
public sealed record MediaVersionDto(Guid Id, string FileName, string ContentType, long SizeBytes, DateTimeOffset ReplacedAt, string ReplacedBy);

internal static class MediaLabelNames
{
    public static IReadOnlyList<string> Of(MediaFile file) => [.. file.Labels.Select(l => l.Name.Value).Order(StringComparer.Ordinal)];
}

public sealed record MediaTextsDto(string Language, string? Alt, string? Caption, string? Transcript, bool HasSubtitles);

internal sealed class GetMediaHandler(IMediaFileRepository files) : IRequestHandler<GetMediaQuery, Result<MediaDetail>>
{
    public async Task<Result<MediaDetail>> Handle(GetMediaQuery query, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(query.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(query.Code);

        var texts = file.Texts.OrderBy(t => t.Language.Value, StringComparer.Ordinal)
            .Select(t => new MediaTextsDto(t.Language.Value, t.Alt, t.Caption, t.Transcript, t.SubtitlesStorageKey is not null))
            .ToList();
        return new MediaDetail(file.Code.Value, MediaKindNames.Of(file.Kind), file.ContentType.Value, file.SizeBytes,
            file.OriginalFileName, file.CreatedAt, file.CreatedBy, MediaStatusNames.Of(file), texts, MediaLabelNames.Of(file),
            file.Author, file.Source, file.License, file.RightsExpireOn, MediaFocalPoint.Of(file), file.DurationSeconds,
            [.. file.Versions.Select(v => new MediaVersionDto(v.Id, v.FileName, v.ContentType.Value, v.SizeBytes, v.ReplacedAt, v.ReplacedBy))]);
    }
}
