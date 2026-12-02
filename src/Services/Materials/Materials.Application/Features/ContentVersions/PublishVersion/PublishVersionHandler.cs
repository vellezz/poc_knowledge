using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

/// <summary>
/// Wczytuje wersję, jej żywy materiał, bieżącą publikację linii i to, co publikacja musi sprawdzić poza agregatem (treść
/// przetworzona bieżącym procesorem, odwołania, które przestały istnieć), i woła <see cref="ContentVersion.Publish"/>.
/// </summary>
internal sealed class PublishVersionHandler(
    IContentVersionRepository versions, IContentRepository contents, IReferenceDirectory directory, IMarkupProcessor markup,
    ICurrentUser user, IClock clock)
    : ICommandHandler<PublishVersion>
{
    public async Task<Result> Handle(PublishVersion command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        var content = version is null ? null : await contents.GetAsync(version.ContentId, cancellationToken);
        if (version is null || content is null) return ContentVersionErrors.NotFound(command.VersionId);
        var currentPublication = await versions.FindPublishedAsync(version.ContentId, version.Language, cancellationToken);
        var brokenReferences = await BrokenReferences.FindAsync(version, directory, cancellationToken);
        return version.Publish(
            content, currentPublication, user.AsEditor(), command.Comment, markup.Process(version.Body.Markdown), brokenReferences, clock.UtcNow);
    }
}
