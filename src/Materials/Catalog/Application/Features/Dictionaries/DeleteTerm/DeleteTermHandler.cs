using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Terms;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Usunięcie miękkie; pojęcia, na które wskazuje opublikowana wersja w tym języku, nie da się usunąć.</summary>
internal sealed class DeleteTermHandler(ITermRepository terms, ICatalogUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<DeleteTerm, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteTerm request, CancellationToken ct)
    {
        var term = await terms.FindAsync(request.Code, request.Language, ct);
        if (term is null)
        {
            return DictionaryFailures.TermNotFound(request.Code, request.Language);
        }

        var deletion = term.Delete(await terms.IsUsedByPublishedVersionAsync(term, ct), clock.GetUtcNow());
        if (!deletion.IsSuccess)
        {
            return deletion;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Done.Value;
    }
}
