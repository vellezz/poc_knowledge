using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record RenameMediaCommand(string Code, string? FileName) : IRequest<Result>;

internal sealed class RenameMediaHandler(IMediaFileRepository files) : IRequestHandler<RenameMediaCommand, Result>
{
    public async Task<Result> Handle(RenameMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (file.Rename(command.FileName).TryGetFailure(out var invalid)) return invalid;
        return await files.SaveChangesAsync(cancellationToken);
    }
}
