using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Terms;
using MediatR;

namespace Materials.Application.Features.Terms.DeleteTerm;

internal sealed class DeleteTermHandler(ITermRepository terms, TimeProvider clock) : IRequestHandler<DeleteTermCommand, Result>
{
    public async Task<Result> Handle(DeleteTermCommand command, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var term = await terms.FindAsync(code, language, cancellationToken);
        if (term is null) return TermErrors.NotFound(code, language);
        if (await terms.IsUsedByPublishedVersionAsync(term, cancellationToken)) return TermErrors.InUse(term.Code, term.Language);
        term.Delete(clock.GetUtcNow());
        return Result.Success();
    }
}
