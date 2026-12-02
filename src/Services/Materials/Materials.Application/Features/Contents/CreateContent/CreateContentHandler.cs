using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Application.Features.Contents.CreateContent;

/// <summary>
/// Slug jest unikalny także wśród materiałów usuniętych; wyścig dwóch utworzeń z tym samym slugiem rozstrzyga indeks
/// unikalny, a ponowione wykonanie przegranego widzi zajęty slug.
/// </summary>
internal sealed class CreateContentHandler(IContentRepository contents, IClock clock) : ICommandHandler<CreateContent, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContent command, CancellationToken cancellationToken)
    {
        var slug = Slug.FromTrusted(command.Slug!);
        if (await contents.SlugExistsAsync(slug, cancellationToken)) return ContentErrors.SlugTaken(slug);
        var content = Content.Create(slug, EnumText.Parse<ContentType>(command.Type!), clock.UtcNow);
        contents.Add(content);
        return content.Id.Value;
    }
}
