using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

internal sealed class ApproveVersionHandler(IContentVersionRepository versions, ICurrentUser user, IClock clock)
    : ICommandHandler<ApproveVersion>
{
    public async Task<Result> Handle(ApproveVersion command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.Approve(user.AsEditor(), command.Comment, clock.UtcNow);
    }
}
