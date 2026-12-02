using Materials.Domain.ContentVersions;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Workflow;

internal sealed class ApproveVersionHandler(IContentVersionRepository versions, TimeProvider clock)
    : ICommandHandler<ApproveVersion, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(ApproveVersion command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        if (version is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        return version
            .Approve(command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow())
            .MapOnRead(_ => TransitionResult.Of(version));
    }
}
