using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

internal sealed class SubmitVersionForReviewHandler(IContentVersionRepository versions, ICurrentUser user, IClock clock)
    : ICommandHandler<SubmitVersionForReview>
{
    public async Task<Result> Handle(SubmitVersionForReview command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.SubmitForReview(user.AsEditor(), command.Comment, clock.UtcNow);
    }
}
