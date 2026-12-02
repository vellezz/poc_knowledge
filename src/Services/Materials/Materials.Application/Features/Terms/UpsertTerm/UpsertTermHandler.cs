using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Terms;

namespace Materials.Application.Features.Terms.UpsertTerm;

internal sealed class UpsertTermHandler(ITermRepository terms, IReferenceDirectory directory, IClock clock)
    : ICommandHandler<UpsertTerm, Result<Upserted<DictionariesTermDto>>>
{
    public async Task<Result<Upserted<DictionariesTermDto>>> Handle(UpsertTerm command, CancellationToken cancellationToken)
    {
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var code = command.Code!.Value;
        var input = command.Input;
        var term = await terms.FindIncludingDeletedAsync(code, language, cancellationToken);
        if (term is not null)
        {
            var revived = term.IsDeleted;
            term.Revise(input.Name!, input.Definition!, clock.UtcNow);
            return new Upserted<DictionariesTermDto>(ToDto(term), Created: revived);
        }

        term = Term.Create(code, language, input.Name!, input.Definition!, clock.UtcNow);
        terms.Add(term);
        return new Upserted<DictionariesTermDto>(ToDto(term), Created: true);
    }

    private static DictionariesTermDto ToDto(Term term) => new(term.Code.Value, term.Language.Value, term.Name, term.Definition, term.UpdatedAt);
}
