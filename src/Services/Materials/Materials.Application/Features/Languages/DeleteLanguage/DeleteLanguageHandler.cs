using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Languages;

namespace Materials.Application.Features.Languages.DeleteLanguage;

/// <summary>Język używany przez wersje lub słowniki zostaje; regułę sprawdza odczyt repozytorium.</summary>
internal sealed class DeleteLanguageHandler(ILanguageRepository languages) : ICommandHandler<DeleteLanguage>
{
    public async Task<Result> Handle(DeleteLanguage command, CancellationToken cancellationToken)
    {
        var language = command.Code is { } code ? await languages.FindAsync(code, cancellationToken) : null;
        if (language is null) return LanguageErrors.NotFound(command.Code);
        if (await languages.IsInUseAsync(language, cancellationToken)) return LanguageErrors.InUse(language.Code);
        languages.Remove(language);
        return Result.Success();
    }
}
