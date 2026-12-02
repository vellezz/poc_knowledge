using Materials.Application.Common;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Application.BuildingBlocks;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents;

internal sealed class CreateContentHandler(
    IContentRepository contents, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateContent, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContent request, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var slugResult = Slug.Create(request.Slug);
        if (!slugResult.IsSuccess)
        {
            errors.AddRange(slugResult.Failure!.Errors);
        }

        if (!EnumText.TryParse<ContentType>(request.Type, out var type))
        {
            errors.Add(ValidationError.ForField("type", CatalogErrors.InvalidValue, "Typ to article, lesson, audio albo video."));
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var slug = slugResult.Value;

        // Slug jest unikalny także wśród materiałów usuniętych (indeks unikalny obejmuje wszystkie wiersze).
        if (await contents.SlugExistsAsync(slug, ct))
        {
            return Content.SlugTaken(slug);
        }

        var content = Content.Create(slug, type, clock.GetUtcNow());
        contents.Add(content);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception exception) when (persistence.IsUniqueViolation(exception, CatalogUniqueRules.ContentSlug))
        {
            return Content.SlugTaken(slug);
        }

        return content.Id.Value;
    }
}
