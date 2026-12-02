using Materials.Domain.ContentVersions;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Workflow;

internal sealed class PublishVersionHandler(IContentVersionRepository versions, ContentPublication publication, TimeProvider clock)
    : ICommandHandler<PublishVersion, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(PublishVersion command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        if (version is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        var published = await publication.PublishAsync(version, command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow(), ct);
        return published.MapOnRead(_ => TransitionResult.Of(version));
    }
}
