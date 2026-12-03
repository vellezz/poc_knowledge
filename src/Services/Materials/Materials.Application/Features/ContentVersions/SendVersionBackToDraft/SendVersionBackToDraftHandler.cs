using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

internal sealed class SendVersionBackToDraftHandler(IContentVersionRepository versions, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<SendVersionBackToDraftCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(SendVersionBackToDraftCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        if (version.SendBackToDraft(user.AsEditor(), command.Comment, clock.GetUtcNow()).TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
