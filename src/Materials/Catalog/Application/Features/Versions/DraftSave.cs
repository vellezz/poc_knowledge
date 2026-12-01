using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>
/// Transakcja zapisu szkicu wspólna dla materiałów i kursów. Kolejność blokad jest taka sama jak w usuwaniu i przejściach:
/// najpierw rodzic (dotknięcie żywego wiersza), potem wiersz wersji (zajęcie po <c>rowVersion</c> klienta), na końcu wiersze
/// podrzędne (zapis jednostki pracy). Przegrana współbieżności (indeks unikalny, ofiara zakleszczenia, zmieniony rowVersion)
/// to porażka zamiast wyjątku; porażka cofa transakcję.
/// </summary>
internal sealed class DraftSave<TVersion, TId, TParent, TParentId>(
    IEditorialParentRepository<TParent, TParentId> parents,
    IEditorialVersionRepository<TVersion, TId, TParentId> versions,
    ICatalogUnitOfWork unitOfWork,
    IPersistenceErrors persistence,
    TimeProvider clock)
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId
    where TParent : class
    where TParentId : struct
{
    /// <param name="version">Wersja wczytana do zapisu, już zmieniona w domenie.</param>
    public async Task<Failure?> SaveAsync(TVersion version, TParentId parentId, byte[] expectedRowVersion, CancellationToken ct)
    {
        try
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

            // Rodzic usunięty po odczycie: zapis nie może się przemknąć.
            if (!await parents.TouchAsync(parentId, clock.GetUtcNow(), ct))
            {
                return DraftFailures.VersionNotFound(version.Id.Value);
            }

            if (!await versions.TryClaimDraftAsync(version, expectedRowVersion, ct))
            {
                return DraftFailures.ConcurrencyConflict();
            }

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return null;
        }
        catch (Exception exception) when (persistence.IsStaleWrite(exception) || persistence.IsConcurrencyLoss(exception))
        {
            return DraftFailures.ConcurrencyConflict();
        }
    }
}
