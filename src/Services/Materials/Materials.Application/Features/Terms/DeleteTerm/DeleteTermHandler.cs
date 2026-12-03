using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;
using MediatR;

namespace Materials.Application.Features.Terms.DeleteTerm;

internal sealed class DeleteTermHandler(ITermRepository terms, TimeProvider clock) : IRequestHandler<DeleteTermCommand, Result>
{
    public async Task<Result> Handle(DeleteTermCommand command, CancellationToken cancellationToken)
    {
        var term = command is { Code: { } code, Language: { } language } ? await terms.FindAsync(code, language, cancellationToken) : null;
        if (term is null) return TermErrors.NotFound(command.Code, command.Language);
        if (await terms.IsUsedByPublishedVersionAsync(term, cancellationToken)) return TermErrors.InUse(term.Code, term.Language);
        term.Delete(clock.GetUtcNow());
        return Result.Success();
    }
}
