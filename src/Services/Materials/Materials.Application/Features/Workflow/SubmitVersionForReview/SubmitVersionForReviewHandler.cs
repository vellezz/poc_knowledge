using Materials.Domain.ContentVersions;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Workflow;

internal sealed class SubmitVersionForReviewHandler(IContentVersionRepository versions, TimeProvider clock)
    : ICommandHandler<SubmitVersionForReview, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(SubmitVersionForReview command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        if (version is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        return version
            .SubmitForReview(command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow())
            .MapOnRead(_ => TransitionResult.Of(version));
    }
}
