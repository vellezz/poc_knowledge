using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record DeleteMediaCommand(string Code) : IRequest<Result>;

internal sealed class DeleteMediaHandler(IMediaFileRepository files, IMediaStorage storage, TimeProvider clock) : IRequestHandler<DeleteMediaCommand, Result>
{
    public async Task<Result> Handle(DeleteMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        file.Delete(clock.GetUtcNow());
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;

        // The row is gone first, so no address is given for an object being removed.
        foreach (var key in file.Texts.Select(t => t.SubtitlesStorageKey).OfType<string>().Prepend(file.StorageKey))
        {
            await storage.DeleteAsync(key, cancellationToken);
        }

        return Result.Success();
    }
}
