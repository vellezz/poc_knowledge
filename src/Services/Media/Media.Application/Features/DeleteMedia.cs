using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record DeleteMediaCommand(string Code) : IRequest<Result>;

internal sealed class DeleteMediaHandler(IMediaFileRepository files, MediaFileRemover remover) : IRequestHandler<DeleteMediaCommand, Result>
{
    public async Task<Result> Handle(DeleteMediaCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        return await remover.RemoveAsync(file, cancellationToken);
    }
}
