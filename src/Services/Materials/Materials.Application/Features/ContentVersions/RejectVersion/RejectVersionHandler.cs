using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

internal sealed class RejectVersionHandler(IContentVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RejectVersionCommand, Result>
{
    public async Task<Result> Handle(RejectVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.Reject(user.AsEditor(), command.Comment, clock.GetUtcNow());
    }
}
