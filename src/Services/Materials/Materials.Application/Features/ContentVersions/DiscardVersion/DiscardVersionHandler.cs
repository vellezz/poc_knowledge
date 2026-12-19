using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.ContentVersions.DiscardVersion;

internal sealed class DiscardVersionHandler(IContentVersionRepository versions, ICurrentUser user) : IRequestHandler<DiscardVersionCommand, Result>
{
    public async Task<Result> Handle(DiscardVersionCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        if (version.CheckDiscardable(editor).TryGetFailure(out var failure)) return failure;
        if (await versions.IsSourceOfAnotherAsync(version.Id, cancellationToken)) return EditorialVersionErrors.SourceOfTranslation;
        versions.Remove(version);
        return Result.Success();
    }
}
