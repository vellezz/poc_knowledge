using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Application.Pipeline;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Workflow;

internal sealed class RejectVersionHandler(IContentVersionRepository versions, TimeProvider clock)
    : ICommandHandler<RejectVersion, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(RejectVersion command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        if (version is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        return version
            .Reject(command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow())
            .MapOnRead(_ => TransitionResult.Of(version));
    }
}
