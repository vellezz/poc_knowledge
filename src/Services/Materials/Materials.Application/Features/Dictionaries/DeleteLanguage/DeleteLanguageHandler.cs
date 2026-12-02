using Materials.Application.BuildingBlocks;
using Materials.Domain.Languages;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

/// <summary>Usunięcie twarde, zablokowane, gdy języka używa wersja albo słownik (tagi, osoby, nieusunięte pojęcia).</summary>
internal sealed class DeleteLanguageHandler(ILanguageRepository languages, IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteLanguage, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteLanguage request, CancellationToken ct)
    {
        var language = await languages.FindAsync(request.Code, ct);
        if (language is null)
        {
            return DictionaryFailures.LanguageNotFound(request.Code);
        }

        var deletion = language.Delete(await languages.IsInUseAsync(language, ct));
        if (!deletion.IsSuccess)
        {
            return deletion;
        }

        languages.Remove(language);
        await unitOfWork.SaveChangesAsync(ct);
        return Done.Value;
    }
}
