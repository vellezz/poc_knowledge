using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

/// <summary>Puts another file under the same code, so it changes in every place that uses it.</summary>
public sealed record ReplaceMediaFileCommand(string Code, Stream Content, string? ContentType, string? FileName) : IRequest<Result<MediaSummary>>;

internal sealed class ReplaceMediaFileHandler(
    IMediaFileRepository files, IMediaStorage storage, MediaFileRemover remover, MediaSettings settings, TimeProvider clock)
    : IRequestHandler<ReplaceMediaFileCommand, Result<MediaSummary>>
{
    public async Task<Result<MediaSummary>> Handle(ReplaceMediaFileCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (!MediaContentType.Create(command.ContentType).TryGetValue(out var type, out var unsupported)) return unsupported;
        if (file.RefuseReplacement(type) is { } refusal) return refusal;

        // As with an upload, the object goes first and a row that is not saved takes it with it; the old one goes last.
        var replaced = file.ContentKeys();
        var replacedVideo = file.Vimeo?.VideoId;
        var key = MediaKey.ForReplacement(file.StorageKey, command.FileName, type);
        if (!(await storage.WriteAsync(key, command.Content, type, cancellationToken)).TryGetValue(out var size, out var tooLarge)) return tooLarge;
        try
        {
            if ((await SaveAsync(file, key, type, size, cancellationToken)).TryGetFailure(out var failure))
            {
                await storage.DeleteAsync(key, CancellationToken.None);
                return failure;
            }
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }

        await remover.RemoveObjectsAsync(file.Code, replaced, replacedVideo, cancellationToken);
        return MediaSummary.Of(file);
    }

    private async Task<Result> SaveAsync(MediaFile file, string key, MediaContentType type, long size, CancellationToken ct)
    {
        if (file.Replace(key, type, size).TryGetFailure(out var invalid)) return invalid;
        if (type.Kind == MediaKind.Audio && settings.AudioProvider == AudioProvider.Vimeo) file.SendToVimeo(clock.GetUtcNow());
        return await files.SaveChangesAsync(ct);
    }
}
