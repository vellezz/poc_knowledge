using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

internal sealed class SendVersionBackToDraftHandler(IContentVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SendVersionBackToDraftCommand, Result>
{
    public async Task<Result> Handle(SendVersionBackToDraftCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.SendBackToDraft(user.AsEditor(), command.Comment, clock.GetUtcNow());
    }
}
