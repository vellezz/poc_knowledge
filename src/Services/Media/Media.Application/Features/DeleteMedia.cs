using Media.Application.Ports;
using Media.Application.Security;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

/// <summary>Puts a file into the bin: readers lose it at once, its objects stay.</summary>
public sealed record DeleteMediaCommand(string Code) : IRequest<Result>;

/// <summary>Takes a file out of the bin.</summary>
public sealed record RestoreMediaCommand(string Code) : IRequest<Result>;

/// <summary>Removes a file of the bin for good, with its objects.</summary>
public sealed record PurgeMediaCommand(string Code) : IRequest<Result>;

internal sealed class DeleteMediaHandler(IMediaFileRepository files, ICurrentUser user, TimeProvider clock) : IRequestHandler<DeleteMediaCommand, Result>
{
    public async Task<Result> Handle(DeleteMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        file.Delete(clock.GetUtcNow(), user.Subject);
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class RestoreMediaHandler(IMediaFileRepository files) : IRequestHandler<RestoreMediaCommand, Result>
{
    public async Task<Result> Handle(RestoreMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindInBinByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotInBin(command.Code);
        file.Restore();
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class PurgeMediaHandler(IMediaFileRepository files, MediaFileRemover remover) : IRequestHandler<PurgeMediaCommand, Result>
{
    public async Task<Result> Handle(PurgeMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindInBinByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotInBin(command.Code);
        return await remover.RemoveAsync(file, cancellationToken);
    }
}
