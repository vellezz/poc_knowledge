using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Contents;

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
