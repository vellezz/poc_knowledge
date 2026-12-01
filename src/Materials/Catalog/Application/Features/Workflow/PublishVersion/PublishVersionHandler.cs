using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Application.Pipeline;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Workflow;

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
