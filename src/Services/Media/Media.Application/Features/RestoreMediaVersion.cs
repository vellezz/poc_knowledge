using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

/// <summary>Brings an earlier version of a file back under the same code; the present one becomes a version.</summary>
public sealed record RestoreMediaVersionCommand(string Code, Guid VersionId) : IRequest<Result<MediaSummary>>;

internal sealed class RestoreMediaVersionHandler(
    IMediaFileRepository files, MediaFileRemover remover, MediaSettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RestoreMediaVersionCommand, Result<MediaSummary>>
{
    public async Task<Result<MediaSummary>> Handle(RestoreMediaVersionCommand command, CancellationToken cancellationToken)
    {
        if (user.Subject is not { } editor) return AuthorizationFailures.EditorRequired;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);

        // What the present file has in Vimeo goes; the restored one is sent there again, from its object in the storage.
        var converted = file.Vimeo is null ? null : MediaKey.Converted(file.StorageKey);
        var video = file.Vimeo?.VideoId;
        var now = clock.GetUtcNow();
        if (file.RestoreVersion(command.VersionId, editor, now).TryGetFailure(out var notFound)) return notFound;
        if (file.Kind == MediaKind.Audio && settings.AudioProvider == AudioProvider.Vimeo) file.SendToVimeo(now);
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;

        await remover.RemoveObjectsAsync(file.Code, converted is null ? [] : [converted], video);
        return MediaSummary.Of(file);
    }
}
