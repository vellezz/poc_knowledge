using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record RegisterVideoCommand(string? FileName, string? ContentType, long SizeBytes, Guid? ContentId, Guid? CourseId, int? DurationSeconds = null)
    : IRequest<Result<RegisteredVideo>>;

/// <summary>The code of the video and the address its file is sent to with the tus protocol, straight to Vimeo.</summary>
public sealed record RegisteredVideo(string Code, Uri UploadUrl);

internal sealed class RegisterVideoHandler(IMediaFileRepository files, IVideoPlatform videos, MediaSettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RegisterVideoCommand, Result<RegisteredVideo>>
{
    public async Task<Result<RegisteredVideo>> Handle(RegisterVideoCommand command, CancellationToken cancellationToken)
    {
        if (user.Subject is not { } editor) return AuthorizationFailures.EditorRequired;
        if (!videos.Enabled) return MediaErrors.VideoNotSupported();
        if (!MediaContentType.Create(command.ContentType).TryGetValue(out var type, out var unsupported)) return unsupported;
        var now = clock.GetUtcNow();
        if (!MediaFolder.Create(command.ContentId, command.CourseId, now).TryGetValue(out var folder, out var ambiguous)) return ambiguous;
        if (MediaFile.RefuseVideo(type, command.SizeBytes, settings.MaxVideoBytes, command.FileName) is { } refusal) return refusal;

        var code = MediaCode.New();
        VideoUpload video;
        try
        {
            video = await videos.CreateAsync(code, command.FileName!, command.SizeBytes, cancellationToken);
        }
        catch (VideoPlatformBusyException)
        {
            return MediaErrors.VideoPlatformBusy();
        }

        // A row that is not saved takes its video with it.
        try
        {
            var key = MediaKey.ForFile(folder, command.FileName, type, code);
            var registration = MediaFile.RegisterVideo(code, key, type, command.SizeBytes, settings.MaxVideoBytes, command.FileName, editor, video.VideoId, now, command.DurationSeconds);
            if (!registration.TryGetValue(out var file, out var invalid))
            {
                await videos.DeleteAsync(video.VideoId, CancellationToken.None);
                return invalid;
            }

            files.Add(file);
            if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict))
            {
                await videos.DeleteAsync(video.VideoId, CancellationToken.None);
                return conflict;
            }

            return new RegisteredVideo(code.Value, video.UploadUrl);
        }
        catch
        {
            await videos.DeleteAsync(video.VideoId, CancellationToken.None);
            throw;
        }
    }
}
