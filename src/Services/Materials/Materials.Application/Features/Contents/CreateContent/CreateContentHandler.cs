using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using MediatR;

namespace Materials.Application.Features.Contents.CreateContent;

internal sealed class CreateContentHandler(IContentRepository contents, TimeProvider clock) : IRequestHandler<CreateContentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContentCommand command, CancellationToken cancellationToken)
    {
        var slug = Slug.FromTrusted(command.Slug!);
        if (await contents.SlugExistsAsync(slug, cancellationToken)) return ContentErrors.SlugTaken(slug);
        var content = Content.Create(slug, EnumText.Parse<ContentType>(command.Type!), clock.GetUtcNow());
        contents.Add(content);
        return content.Id.Value;
    }
}
