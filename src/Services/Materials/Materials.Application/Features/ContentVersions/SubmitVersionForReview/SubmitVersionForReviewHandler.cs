using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

internal sealed class SubmitVersionForReviewHandler(IContentVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SubmitVersionForReviewCommand, Result>
{
    public async Task<Result> Handle(SubmitVersionForReviewCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        return version is null
            ? ContentVersionErrors.NotFound(command.VersionId)
            : version.SubmitForReview(user.AsEditor(), command.Comment, clock.GetUtcNow());
    }
}
