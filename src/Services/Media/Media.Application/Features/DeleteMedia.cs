using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Media.Application.Features;

public sealed record DeleteMediaCommand(string Code) : IRequest<Result>;

internal sealed partial class DeleteMediaHandler(
    IMediaFileRepository files, IMediaStorage storage, IVideoPlatform videos, TimeProvider clock, ILogger<DeleteMediaHandler> logger)
    : IRequestHandler<DeleteMediaCommand, Result>
{
    public async Task<Result> Handle(DeleteMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        file.Delete(clock.GetUtcNow());
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;

        // The row is gone first, so no address is given for an object being removed.
        foreach (var key in file.StorageKeys())
        {
            await storage.DeleteAsync(key, cancellationToken);
        }

        if (file.Vimeo?.VideoId is not { } videoId) return Result.Success();
        try
        {
            await videos.DeleteAsync(videoId, cancellationToken);
        }
        catch (VideoPlatformBusyException e)
        {
            LogVideoLeft(logger, videoId, command.Code, e); // the file is deleted for everyone; only its private video stays in the account
        }

        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Film {VideoId} usuniętego pliku {Code} został w Vimeo; trzeba go usunąć ręcznie.")]
    private static partial void LogVideoLeft(ILogger logger, string videoId, string code, Exception exception);
}
