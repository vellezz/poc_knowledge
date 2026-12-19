using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.ContentVersions.ConfirmTranslation;

internal sealed class ConfirmTranslationHandler(IContentVersionRepository versions, ICurrentUser user) : IRequestHandler<ConfirmTranslationCommand, Result>
{
    public async Task<Result> Handle(ConfirmTranslationCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var currentSource = await versions.FindCurrentSourceAsync(version, cancellationToken);
        return version.ConfirmTranslation(editor, currentSource);
    }
}
