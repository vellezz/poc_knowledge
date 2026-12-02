using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

internal sealed class WithdrawVersionHandler(IContentVersionRepository versions, IContentRepository contents, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<WithdrawVersionCommand, Result>
{
    public async Task<Result> Handle(WithdrawVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return ContentVersionErrors.NotFound(command.VersionId);
        return version.Withdraw(content, user.AsEditor(), command.Comment, clock.GetUtcNow());
    }
}
