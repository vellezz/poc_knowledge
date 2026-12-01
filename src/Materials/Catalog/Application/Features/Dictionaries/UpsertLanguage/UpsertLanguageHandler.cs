using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Languages;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Słownik języków (D8): nowy wpis bez migracji; kolacja musi istnieć w SQL Serverze (zapytania sortujące jej używają).</summary>
internal sealed class UpsertLanguageHandler(ILanguageRepository languages, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IRequestHandler<UpsertLanguage, Result<Upserted<LanguageDto>>>
{
    public async Task<Result<Upserted<LanguageDto>>> Handle(UpsertLanguage request, CancellationToken ct)
    {
        var input = request.Input;
        var errors = new List<ValidationError>();
        var code = LanguageCode.Create(request.Code);
        if (!code.IsSuccess)
        {
            errors.AddRange(code.Failure!.Errors);
        }

        FieldRules.RequiredText(errors, "name", input.Name, Language.NameMaxLength);
        var collation = Collation.Create(input.Collation);
        if (!collation.IsSuccess)
        {
            errors.AddRange(collation.Failure!.Errors);
        }
        else if (!await languages.CollationExistsAsync(collation.Value, ct))
        {
            errors.Add(ValidationError.ForField("collation", CatalogErrors.UnknownCollation, $"SQL Server nie zna kolacji '{input.Collation}'."));
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var name = input.Name!;
        return await DictionaryUpsert.WithRetryAsync<Upserted<LanguageDto>>(unitOfWork, persistence, async () =>
        {
            var language = await languages.FindAsync(code.Value.Value, ct);
            var created = language is null;
            if (language is null)
            {
                language = Language.Create(code.Value, name, collation.Value);
                languages.Add(language);
            }
            else
            {
                language.Describe(name, collation.Value);
            }

            return () => new Upserted<LanguageDto>(new LanguageDto(language.Code.Value, language.Name, language.Collation.Value), created);
        }, ct);
    }
}
