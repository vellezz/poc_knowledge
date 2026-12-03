using Materials.Application.BuildingBlocks;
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
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveVersionCommand, Result<SavedVersion>>
{
    public async Task<Result<SavedVersion>> Handle(SaveVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetForRevisionAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return ContentVersionErrors.NotFound(command.VersionId);
        if (version.RowVersion != command.RowVersion) return PersistenceConflicts.ConcurrencyConflict;
        var revision = command.Input.ToRevision();
        var markup = markupProcessor.Process(command.Input.BodyMarkdown ?? string.Empty);
        var unknownCodes = await new ReferenceChecks(directory).FindUnknownAsync(version.Language, command.Input, markup, revision, cancellationToken);
        var revised = version.Revise(content, user.AsEditor(), revision, markup, unknownCodes, clock.GetUtcNow());
        if (revised.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SavedVersion(WrittenVersion.From(version), await versions.IsStaleAsync(version, cancellationToken));
    }
}
