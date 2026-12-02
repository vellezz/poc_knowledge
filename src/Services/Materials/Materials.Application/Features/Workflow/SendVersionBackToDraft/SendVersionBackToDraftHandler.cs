using Materials.Domain.ContentVersions;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Workflow;

internal sealed class SendVersionBackToDraftHandler(IContentVersionRepository versions, TimeProvider clock)
    : ICommandHandler<SendVersionBackToDraft, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(SendVersionBackToDraft command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        if (version is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        return version
            .SendBackToDraft(command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow())
            .MapOnRead(_ => TransitionResult.Of(version));
    }
}
