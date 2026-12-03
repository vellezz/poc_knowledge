using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

internal sealed class PublishVersionHandler(
    IContentVersionRepository versions, IContentRepository contents, ReferenceCheck references, IMarkupProcessor markup,
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<PublishVersionCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(PublishVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var currentPublication = await versions.FindPublishedAsync(version.ContentId, version.Language, cancellationToken);
        var body = markup.Process(version.Body.Markdown);
        var brokenReferences = await references.FindUnknownAsync(version, body, cancellationToken);
        var published = ContentLifecycle.Publish(content, version, currentPublication, user.AsEditor(), command.Comment, body, brokenReferences, clock.GetUtcNow());
        if (published.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
