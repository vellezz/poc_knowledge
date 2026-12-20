using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using MediatR;

namespace Materials.Application.Features.Contents.RestoreContent;

internal sealed class RestoreContentHandler(IContentRepository contents, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RestoreContentCommand, Result>
{
    public async Task<Result> Handle(RestoreContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var content = await contents.GetDeletedAsync(ContentId.From(command.ContentId), cancellationToken);
        if (content is null) return ContentErrors.NotInBin(command.ContentId);
        return content.Restore(editor, clock.GetUtcNow());
    }
}
