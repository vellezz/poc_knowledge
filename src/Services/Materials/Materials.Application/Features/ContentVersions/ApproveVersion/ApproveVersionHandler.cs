using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

internal sealed class ApproveVersionHandler(IContentVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ApproveVersionCommand, Result>
{
    public async Task<Result> Handle(ApproveVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.Approve(user.AsEditor(), command.Comment, clock.GetUtcNow());
    }
}
