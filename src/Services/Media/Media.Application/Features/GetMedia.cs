using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record GetMediaQuery(string Code) : IRequest<Result<MediaDetail>>;

public sealed record MediaDetail(
    string Code, string Kind, string ContentType, long SizeBytes, string OriginalFileName, DateTimeOffset CreatedAt, string CreatedBy,
    string Status, IReadOnlyList<MediaTextsDto> Texts);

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
            file.OriginalFileName, file.CreatedAt, file.CreatedBy, MediaStatusNames.Of(file), texts);
    }
}
