using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

internal sealed class WithdrawVersionHandler(IContentVersionRepository versions, IContentRepository contents, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<WithdrawVersionCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(WithdrawVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return EditorialVersionErrors.NotFound(command.VersionId);
        if (version.Withdraw(content.Slug, user.AsEditor(), command.Comment, clock.GetUtcNow()).TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
