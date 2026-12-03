using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Languages;
using MediatR;

namespace Materials.Application.Features.Languages.DeleteLanguage;

internal sealed class DeleteLanguageHandler(ILanguageRepository languages) : IRequestHandler<DeleteLanguageCommand, Result>
{
    public async Task<Result> Handle(DeleteLanguageCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        var language = await languages.FindAsync(code, cancellationToken);
        if (language is null) return LanguageErrors.NotFound(code);
        if (await languages.IsInUseAsync(language, cancellationToken)) return LanguageErrors.InUse(language.Code);
        languages.Remove(language);
        return Result.Success();
    }
}
