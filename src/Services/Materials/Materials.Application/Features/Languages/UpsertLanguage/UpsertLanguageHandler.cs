using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;

namespace Materials.Application.Features.Languages.UpsertLanguage;

/// <summary>Język z kolacją, którą zna SQL Server (kolacja porządkuje teksty w tym języku).</summary>
internal sealed class UpsertLanguageHandler(ILanguageRepository languages) : ICommandHandler<UpsertLanguage, Result<Upserted<LanguageDto>>>
{
    public async Task<Result<Upserted<LanguageDto>>> Handle(UpsertLanguage command, CancellationToken cancellationToken)
    {
        var collation = Collation.FromTrusted(command.Input.Collation!);
        if (!await languages.CollationExistsAsync(collation, cancellationToken)) return LanguageErrors.UnknownCollation(command.Input.Collation!);
        var name = command.Input.Name!;
        var language = await languages.FindAsync(command.Code, cancellationToken);
        if (language is not null)
        {
            language.Describe(name, collation);
            return new Upserted<LanguageDto>(ToDto(language), Created: false);
        }

        language = Language.Create(LanguageCode.FromTrusted(command.Code), name, collation);
        languages.Add(language);
        return new Upserted<LanguageDto>(ToDto(language), Created: true);
    }

    private static LanguageDto ToDto(Language language) => new(language.Code.Value, language.Name, language.Collation.Value);
}
