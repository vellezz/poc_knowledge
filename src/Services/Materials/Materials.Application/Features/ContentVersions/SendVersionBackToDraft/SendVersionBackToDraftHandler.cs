using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

internal sealed class SendVersionBackToDraftHandler(IContentVersionRepository versions, ICurrentUser user, IClock clock)
    : ICommandHandler<SendVersionBackToDraft>
{
    public async Task<Result> Handle(SendVersionBackToDraft command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.SendBackToDraft(user.AsEditor(), command.Comment, clock.UtcNow);
    }
}
