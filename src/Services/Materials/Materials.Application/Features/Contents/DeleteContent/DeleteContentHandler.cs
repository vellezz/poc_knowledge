using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using MediatR;

namespace Materials.Application.Features.Contents.DeleteContent;

internal sealed class DeleteContentHandler(IContentRepository contents, IContentVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<DeleteContentCommand, Result>
{
    public async Task<Result> Handle(DeleteContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var contentId = ContentId.From(command.ContentId);
        var content = await contents.GetAsync(contentId, cancellationToken);
        if (content is null) return ContentErrors.NotFound(command.ContentId);
        var usage = await contents.FindUsageAsync(contentId, cancellationToken);
        var publishedVersions = await versions.ListPublishedAsync(contentId, cancellationToken);
        return ContentLifecycle.Delete(content, usage, publishedVersions, editor, clock.GetUtcNow());
    }
}
