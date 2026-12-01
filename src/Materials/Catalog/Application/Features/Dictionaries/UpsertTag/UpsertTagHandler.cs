using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Tags;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Tag: wpis na kod i język.</summary>
internal sealed class UpsertTagHandler(
    ITagRepository tags, IReferenceDirectory directory, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IRequestHandler<UpsertTag, Result<Upserted<TagDto>>>
{
    public async Task<Result<Upserted<TagDto>>> Handle(UpsertTag request, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var key = await DictionaryKeys.ValidateAsync(directory, request.Code, request.Language, errors, ct);
        FieldRules.RequiredText(errors, "name", request.Input.Name, Tag.NameMaxLength);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var (code, language) = key!.Value;
        var name = request.Input.Name!;
        return await DictionaryUpsert.WithRetryAsync<Upserted<TagDto>>(unitOfWork, persistence, async () =>
        {
            var tag = await tags.FindAsync(code.Value, language.Value, ct);
            var created = tag is null;
            if (tag is null)
            {
                tag = Tag.Create(code, language, name);
                tags.Add(tag);
            }
            else
            {
                tag.Rename(name);
            }

            return () => new Upserted<TagDto>(new TagDto(tag.Code.Value, tag.Language.Value, tag.Name), created);
        }, ct);
    }
}
