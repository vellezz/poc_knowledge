using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

/// <summary>Puts another file under the same code, so it changes in every place that uses it.</summary>
public sealed record ReplaceMediaFileCommand(string Code, Stream Content, string? ContentType, string? FileName, int? DurationSeconds = null) : IRequest<Result<MediaSummary>>;

internal sealed class ReplaceMediaFileHandler(
    IMediaFileRepository files, IMediaStorage storage, MediaFileRemover remover, MediaSettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReplaceMediaFileCommand, Result<MediaSummary>>
{
    public async Task<Result<MediaSummary>> Handle(ReplaceMediaFileCommand command, CancellationToken cancellationToken)
    {
        if (user.Subject is not { } editor) return AuthorizationFailures.EditorRequired;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (!MediaContentType.Create(command.ContentType).TryGetValue(out var type, out var unsupported)) return unsupported;
        if (file.RefuseReplacement(type) is { } refusal) return refusal;

        // As with an upload, the object goes first and a row that is not saved takes it with it. The old object stays as a version;
        // what it had in Vimeo goes, and is made again from that object when the version is restored.
        var replaced = file.Vimeo is null ? null : MediaKey.Converted(file.StorageKey);
        var replacedVideo = file.Vimeo?.VideoId;
        var key = MediaKey.ForReplacement(file.StorageKey, command.FileName, type);
        if (!(await storage.WriteAsync(key, command.Content, type, cancellationToken)).TryGetValue(out var size, out var tooLarge)) return tooLarge;
        IReadOnlyList<string> dropped;
        try
        {
            if (!(await SaveAsync(file, key, type, size, editor, command.DurationSeconds, cancellationToken)).TryGetValue(out dropped!, out var failure))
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

        // Only after the row is saved: from here on the new object is the file, whatever happens to the old ones.
        await remover.RemoveObjectsAsync(file.Code, replaced is null ? dropped : [.. dropped, replaced], replacedVideo);
        return MediaSummary.Of(file);
    }

    private async Task<Result<IReadOnlyList<string>>> SaveAsync(
        MediaFile file, string key, MediaContentType type, long size, string editor, int? durationSeconds, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!file.Replace(key, type, size, editor, now, durationSeconds).TryGetValue(out var dropped, out var invalid)) return invalid;
        if (type.Kind == MediaKind.Audio && settings.AudioProvider == AudioProvider.Vimeo) file.SendToVimeo(now);
        if ((await files.SaveChangesAsync(ct)).TryGetFailure(out var conflict)) return conflict;
        return Result<IReadOnlyList<string>>.Success(dropped);
    }
}
