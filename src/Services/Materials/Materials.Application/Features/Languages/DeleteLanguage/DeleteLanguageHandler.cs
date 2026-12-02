using Materials.Domain.BuildingBlocks;
using Materials.Domain.Languages;
using MediatR;

namespace Materials.Application.Features.Languages.DeleteLanguage;

internal sealed class DeleteLanguageHandler(ILanguageRepository languages) : IRequestHandler<DeleteLanguageCommand, Result>
{
    public async Task<Result> Handle(DeleteLanguageCommand command, CancellationToken cancellationToken)
    {
        var language = command.Code is { } code ? await languages.FindAsync(code, cancellationToken) : null;
        if (language is null) return LanguageErrors.NotFound(command.Code);
        if (await languages.IsInUseAsync(language, cancellationToken)) return LanguageErrors.InUse(language.Code);
        languages.Remove(language);
        return Result.Success();
    }
}
