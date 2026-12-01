using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>
/// Miękkie usunięcie materiału (D11) w jednej transakcji: zajęcie wiersza materiału na początku, potem reguły blokady
/// (<see cref="Content.Delete"/>), a na końcu zdjęcie opublikowanych wersji (z <c>ContentWithdrawn</c> na każdy język);
/// wersje niepublikowane zostają bez zmian.
/// </summary>
internal sealed class DeleteContentHandler(
    IContentRepository contents, IContentVersionRepository versions, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<DeleteContent, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteContent request, CancellationToken ct)
    {
        try
        {
            return await RunAsync(request, ct);
        }
        catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Materiał zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }
    }

    private async Task<Result<Done>> RunAsync(DeleteContent request, CancellationToken ct)
    {
        var contentId = ContentId.From(request.ContentId);
        var content = await contents.FindAsync(contentId, ct);
        if (content is null)
        {
            return NotFound(request.ContentId);
        }

        if (EditorialWorkflow.AuthorizeDeletion(request.Grants.ToActor(request.UserId)) is { IsSuccess: false } forbidden)
        {
            return forbidden.Failure!;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();

        // Zajęcie wiersza materiału na początku: czeka na trwające przejścia (trzymają blokadę współdzieloną),
        // a przejścia i zapisy zaczęte później widzą materiał jako usunięty. Zwrot bez zatwierdzenia cofa zajęcie.
        if (!await contents.TryClaimDeletionAsync(contentId, now, ct))
        {
            return NotFound(request.ContentId);
        }

        var deleted = content.Delete(await contents.FindUsageAsync(contentId, ct), now);
        if (!deleted.IsSuccess)
        {
            return deleted.Failure!;
        }

        if (await versions.WithdrawPublishedAsync(contentId, ct) is not { } withdrawn)
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersje materiału zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }

        content.RecordWithdrawnOnDeletion(withdrawn, request.UserId, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Done.Value;
    }

    private static Failure NotFound(Guid contentId) => Failure.NotFound($"Materiał {contentId} nie istnieje.");
}
