using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;

namespace Materials.Application.Features.Terms.DeleteTerm;

internal sealed class DeleteTermHandler(ITermRepository terms, IClock clock) : ICommandHandler<DeleteTerm>
{
    public async Task<Result> Handle(DeleteTerm command, CancellationToken cancellationToken)
    {
        var term = command is { Code: { } code, Language: { } language } ? await terms.FindAsync(code, language, cancellationToken) : null;
        if (term is null) return TermErrors.NotFound(command.Code, command.Language);
        return term.Delete(await terms.IsUsedByPublishedVersionAsync(term, cancellationToken), clock.UtcNow);
    }
}
