using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.Contents.DeleteContent;

internal sealed class DeleteContentHandler(IContentRepository contents, IContentVersionRepository versions, ICurrentUser user, IClock clock)
    : ICommandHandler<DeleteContent>
{
    public async Task<Result> Handle(DeleteContent command, CancellationToken cancellationToken)
    {
        var contentId = ContentId.From(command.ContentId);
        var content = await contents.GetAsync(contentId, cancellationToken);
        if (content is null) return ContentErrors.NotFound(command.ContentId);
        var usage = await contents.FindUsageAsync(contentId, cancellationToken);
        var publishedVersions = await versions.ListPublishedAsync(contentId, cancellationToken);
        return content.Delete(user.AsEditor(), usage, publishedVersions, clock.UtcNow);
    }
}
