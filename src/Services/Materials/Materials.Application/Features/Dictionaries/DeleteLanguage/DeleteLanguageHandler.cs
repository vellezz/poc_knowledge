using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Languages;

namespace Materials.Application.Features.Dictionaries;

internal sealed class DeleteLanguageHandler(ILanguageRepository languages) : ICommandHandler<DeleteLanguage>
{
    public async Task<Result> Handle(DeleteLanguage command, CancellationToken cancellationToken)
    {
        var language = await languages.FindAsync(command.Code, cancellationToken);
        if (language is null) return LanguageErrors.NotFound(command.Code);
        var deletion = language.Delete(await languages.IsInUseAsync(language, cancellationToken));
        if (deletion.IsSuccess) languages.Remove(language);
        return deletion;
    }
}
