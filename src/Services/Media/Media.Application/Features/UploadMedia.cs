using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record UploadMediaCommand(Stream Content, string? ContentType, long SizeBytes, string? FileName) : IRequest<Result<MediaSummary>>;

internal sealed class UploadMediaHandler(IMediaFileRepository files, IMediaStorage storage, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<UploadMediaCommand, Result<MediaSummary>>
{
    public async Task<Result<MediaSummary>> Handle(UploadMediaCommand command, CancellationToken cancellationToken)
    {
        if (user.Subject is not { } editor) return AuthorizationFailures.EditorRequired;
        if (!MediaContentType.Create(command.ContentType).TryGetValue(out var type, out var unsupported)) return unsupported;
        var upload = MediaFile.Upload(MediaCode.New(), type, command.SizeBytes, command.FileName, editor, clock.GetUtcNow());
        if (!upload.TryGetValue(out var file, out var invalid)) return invalid;

        // The object goes first: a row never points at an object that is not there. A row that is not saved takes its object with it.
        await storage.UploadAsync(file.StorageKey, command.Content, type.Value, cancellationToken);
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
