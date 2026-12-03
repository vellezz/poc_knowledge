using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Application.Features.ContentVersions.TransitionVersion;

internal sealed class TransitionVersionHandler(
    IContentVersionRepository versions, IContentRepository contents, ReferenceCheck references, IMarkupProcessor markup,
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : TransitionHandler<TransitionVersionCommand, ContentVersion, ContentVersionId>(user, clock, unitOfWork)
{
    protected override Task<ContentVersion?> FindVersionAsync(ContentVersionId versionId, CancellationToken ct) => versions.GetAsync(versionId, ct);

    protected override async Task<Result> PublishAsync(
        ContentVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var content = await contents.GetAsync(version.ContentId, ct);
        if (content is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        var currentPublication = await versions.FindPublishedAsync(version.ContentId, version.Language, ct);
        var body = markup.Process(version.Body.Markdown);
        var brokenReferences = await references.FindUnknownAsync(version, body, ct);
        return ContentLifecycle.Publish(content, version, currentPublication, editor, comment, body, brokenReferences, now);
    }

    protected override async Task<Result> WithdrawAsync(
        ContentVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var content = await contents.GetAsync(version.ContentId, ct);
        if (content is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        return version.Withdraw(content.Slug, editor, comment, now);
    }
}
