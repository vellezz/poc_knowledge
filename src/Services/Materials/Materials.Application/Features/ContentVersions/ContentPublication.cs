using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Application.Features.ContentVersions;

// Publishing is the same whether an editor asks for it or its planned time has come.
internal sealed class ContentPublication(IContentVersionRepository versions, IContentRepository contents, ReferenceCheck references, IMarkupProcessor markup)
{
    public async Task<Result> PublishAsync(ContentVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var content = await contents.GetAsync(version.ContentId, ct);
        if (content is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        var currentPublication = await versions.FindPublishedAsync(version.ContentId, version.Language, ct);
        var body = markup.Process(version.Body.Markdown);
        var brokenReferences = await references.FindUnknownAsync(version, body, ct);
        return ContentLifecycle.Publish(content, version, currentPublication, editor, comment, body, brokenReferences, now);
    }
}
