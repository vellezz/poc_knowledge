using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Terms;
using MediatR;

namespace Materials.Application.Features.Terms.UpsertTerm;

internal sealed class UpsertTermHandler(ITermRepository terms, IReferenceDirectory directory, TimeProvider clock)
    : IRequestHandler<UpsertTermCommand, Result<Upserted<DictionariesTermDto>>>
{
    public async Task<Result<Upserted<DictionariesTermDto>>> Handle(UpsertTermCommand command, CancellationToken cancellationToken)
    {
        if (command.Code is not { } code) return CodeFormat.Invalid(DictionaryCode.MaxLength);
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var input = command.Input;
        var term = await terms.FindIncludingDeletedAsync(code, language, cancellationToken);
        if (term is not null)
        {
            var revived = term.IsDeleted;
            if (term.Revise(input.Name, input.Definition, clock.GetUtcNow()).TryGetFailure(out var invalid)) return invalid;
            return new Upserted<DictionariesTermDto>(ToDto(term), Created: revived);
        }

        if (!Term.Create(code, language, input.Name, input.Definition, clock.GetUtcNow()).TryGetValue(out term, out var failure)) return failure;
        terms.Add(term);
        return new Upserted<DictionariesTermDto>(ToDto(term), Created: true);
    }

    private static DictionariesTermDto ToDto(Term term) => new(term.Code.Value, term.Language.Value, term.Name, term.Definition, term.UpdatedAt);
}
