using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using MediatR;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

internal sealed class SaveVersionHandler(
    IContentVersionRepository versions, IContentRepository contents, IReferenceDirectory directory, IMarkupProcessor markupProcessor,
    ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SaveVersion, Result>
{
    public async Task<Result> Handle(SaveVersion command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return ContentVersionErrors.NotFound(command.VersionId);
        var revision = command.Command.ToRevision();
        var markup = markupProcessor.Process(command.Command.BodyMarkdown ?? string.Empty);
        var unknownCodes = await new ReferenceChecks(directory).FindUnknownAsync(version.Language, command.Command, markup, revision, cancellationToken);
        return version.Revise(content, user.AsEditor(), command.RowVersion, revision, markup, unknownCodes, clock.GetUtcNow());
    }
}
