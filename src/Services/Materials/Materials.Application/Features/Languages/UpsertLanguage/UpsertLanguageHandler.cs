using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Languages;
using MediatR;

namespace Materials.Application.Features.Languages.UpsertLanguage;

internal sealed class UpsertLanguageHandler(ILanguageRepository languages) : IRequestHandler<UpsertLanguageCommand, Result<Upserted<LanguageDto>>>
{
    public async Task<Result<Upserted<LanguageDto>>> Handle(UpsertLanguageCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!Collation.Create(command.Input.Collation).TryGetValue(out var collation, out var invalidCollation)) return invalidCollation;
        if (!await languages.CollationExistsAsync(collation, cancellationToken)) return LanguageErrors.UnknownCollation(collation);
        var language = await languages.FindAsync(code, cancellationToken);
        if (language is not null)
        {
            if (language.Describe(command.Input.Name, collation).TryGetFailure(out var invalid)) return invalid;
            return new Upserted<LanguageDto>(ToDto(language), Created: false);
        }

        if (!Language.Create(code, command.Input.Name, collation).TryGetValue(out language, out var failure)) return failure;
        languages.Add(language);
        return new Upserted<LanguageDto>(ToDto(language), Created: true);
    }

    private static LanguageDto ToDto(Language language) => new(language.Code.Value, language.Name, language.Collation.Value);
}
