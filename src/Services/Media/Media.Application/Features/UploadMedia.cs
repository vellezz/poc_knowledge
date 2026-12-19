using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

// Content is the request body read forward once; its size is known only after it has been stored.
public sealed record UploadMediaCommand(
    Stream Content, string? ContentType, string? FileName, Guid? ContentId = null, Guid? CourseId = null) : IRequest<Result<MediaSummary>>;

internal sealed class UploadMediaHandler(
    IMediaFileRepository files, IMediaStorage storage, MediaSettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<UploadMediaCommand, Result<MediaSummary>>
{
    public async Task<Result<MediaSummary>> Handle(UploadMediaCommand command, CancellationToken cancellationToken)
    {
        if (user.Subject is not { } editor) return AuthorizationFailures.EditorRequired;
        if (!MediaContentType.Create(command.ContentType).TryGetValue(out var type, out var unsupported)) return unsupported;
        if (type.Kind == MediaKind.Video) return MediaErrors.UnsupportedMediaType(command.ContentType);
        var now = clock.GetUtcNow();
        if (!MediaFolder.Create(command.ContentId, command.CourseId, now).TryGetValue(out var folder, out var ambiguous)) return ambiguous;
        var code = MediaCode.New();
        var key = MediaKey.ForFile(folder, command.FileName, type, code);
        var maxBytes = MediaLimits.MaxBytes(type.Kind);
        var content = new SizeLimitedStream(command.Content, maxBytes);

        // The object goes first: a row never points at an object that is not there. A row that is not saved takes its object with it.
        try
        {
            await storage.UploadAsync(key, content, type.Value, cancellationToken);
        }
        catch when (content.Exceeded)
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            return MediaErrors.TooLarge(type.Kind, maxBytes);
        }

        var upload = MediaFile.Upload(code, key, type, content.BytesRead, command.FileName, editor, now);
        if (!upload.TryGetValue(out var file, out var invalid))
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            return invalid;
        }

        if (type.Kind == MediaKind.Audio && settings.AudioProvider == AudioProvider.Vimeo) file.SendToVimeo(now);

        try
        {
            files.Add(file);
            if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict))
            {
                await storage.DeleteAsync(file.StorageKey, CancellationToken.None);
                return conflict;
            }
        }
        catch
        {
            await storage.DeleteAsync(file.StorageKey, CancellationToken.None);
            throw;
        }

        return MediaSummary.Of(file);
    }
}
