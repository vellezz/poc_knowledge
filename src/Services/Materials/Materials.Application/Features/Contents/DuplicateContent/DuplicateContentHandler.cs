using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.Contents.DuplicateContent;

internal sealed class DuplicateContentHandler(
    IContentRepository contents, IContentVersionRepository versions, IMarkupProcessor markup,
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<DuplicateContentCommand, Result<DuplicatedContent>>
{
    public async Task<Result<DuplicatedContent>> Handle(DuplicateContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var original = await versions.GetAsync(ContentVersionId.From(command.VersionId), cancellationToken);
        if (original is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var content = await contents.GetAsync(original.ContentId, cancellationToken);
        if (content is null) return ContentErrors.NotFound(original.ContentId.Value);
        var body = markup.Process(original.Body.Markdown);
        if (!content.Duplicate(original, body, editor, clock.GetUtcNow()).TryGetValue(out var duplicate, out var failure)) return failure;
        contents.Add(duplicate.Content);
        versions.Add(duplicate.Draft);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new DuplicatedContent(duplicate.Content.Id.Value, duplicate.Draft.Id.Value);
    }
}
