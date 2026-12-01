using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Application.Pipeline;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Workflow;

internal sealed class WithdrawVersionHandler(IContentVersionRepository versions, IContentRepository contents, TimeProvider clock)
    : ICommandHandler<WithdrawVersion, TransitionResult>
{
    public async Task<Result<TransitionResult>> Handle(WithdrawVersion command, CancellationToken ct)
    {
        var versionId = ContentVersionId.From(command.VersionId);
        var version = await versions.GetAsync(versionId, ct);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, ct);
        if (version is null || content is null)
        {
            return ContentVersion.NotFound(versionId);
        }

        return version
            .Withdraw(content, command.Grants.ToActor(command.UserId), command.Comment, clock.GetUtcNow())
            .MapOnRead(_ => TransitionResult.Of(version));
    }
}
