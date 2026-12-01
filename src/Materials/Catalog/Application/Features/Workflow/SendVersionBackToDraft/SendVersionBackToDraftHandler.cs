using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Application.Pipeline;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Workflow;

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
