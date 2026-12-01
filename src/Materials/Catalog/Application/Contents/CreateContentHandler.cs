using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;
using ContentType = Materials.Catalog.Domain.Common.ContentType;
using EnumText = Materials.Catalog.Domain.Common.EnumText;

namespace Materials.Catalog.Application.Contents;

internal sealed class CreateContentHandler(
    IContentRepository contents, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateContent, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateContent request, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        if (!Slug.TryCreate(request.Slug, out var slug))
        {
            FieldRules.Code(errors, "slug", request.Slug, Slug.MaxLength);
        }

        if (!EnumText.TryParse<ContentType>(request.Type, out var type))
        {
            errors.Add(ValidationError.ForField("type", CatalogErrors.InvalidValue, "Typ to article, lesson, audio albo video."));
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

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
