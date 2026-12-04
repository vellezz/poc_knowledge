using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using MediatR;

namespace Materials.Application.Features.Contents.CreateContent;

internal sealed class CreateContentHandler(IContentRepository contents, TimeProvider clock) : IRequestHandler<CreateContentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContentCommand command, CancellationToken cancellationToken)
    {
        if (!Slug.Create(command.Slug).TryGetValue(out var slug, out var invalid)) return invalid;
        if (!EnumText.TryParse<ContentType>(command.Type, out var type)) return ContentErrors.UnknownType;
        if (await contents.SlugExistsAsync(slug, cancellationToken)) return ContentErrors.SlugTaken(slug);
        var content = Content.Create(slug, type, clock.GetUtcNow());
        contents.Add(content);
        return content.Id.Value;
    }
}
