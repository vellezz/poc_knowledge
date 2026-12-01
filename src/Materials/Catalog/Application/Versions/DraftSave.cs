using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Versions;

/// <summary>
/// Szkielet zapisu szkicu wspólny dla materiałów i kursów. Kolejność blokad jest taka sama jak w usuwaniu i przejściach:
/// najpierw rodzic (dotknięcie żywego wiersza), potem wiersz wersji (zajęcie po <c>rowVersion</c>), na końcu wiersze podrzędne.
/// Przegrana współbieżności (indeks unikalny, ofiara zakleszczenia, zmieniony rowVersion) to jedna porażka zamiast wyjątku.
/// </summary>
internal static class DraftSave
{
    /// <summary>Wykonuje <paramref name="body"/> w transakcji; porażka z ciała cofa transakcję, sukces ją zatwierdza.</summary>
    public static async Task<Failure?> RunAsync(CatalogDbContext db, Func<Task<Failure?>> body, Failure conflict, CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (await body() is { } failure)
            {
                return failure;
            }

            await transaction.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return conflict;
        }
        catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
        {
            return conflict;
        }
    }

    /// <summary>
    /// Dotyka żywego rodzica (<paramref name="touchParent"/>: 0 wierszy = usunięty → <paramref name="notFound"/>), potem zajmuje
    /// szkic warunkowo na <paramref name="rowVersion"/> klienta (0 wierszy → <paramref name="conflict"/>). Zwraca rowVersion po zajęciu.
    /// </summary>
    public static async Task<Result<byte[]>> ClaimAsync<TVersion>(
        DbSet<TVersion> versions, Guid versionId, byte[] rowVersion, Func<Task<bool>> touchParent,
        Failure notFound, Failure conflict, CancellationToken ct)
        where TVersion : class, IWorkflowVersion
    {
        if (!await touchParent())
        {
            return notFound;
        }

        var claimed = await versions
            .Where(v => v.Id == versionId && v.RowVersion == rowVersion && v.State == VersionState.Draft)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, v => v.Title), ct);
        if (claimed == 0)
        {
            return conflict;
        }

        return await versions.Where(v => v.Id == versionId).Select(v => v.RowVersion).SingleAsync(ct);
    }

    /// <summary>
    /// Wiersz wersji zawsze trafia do UPDATE (także gdy zmieniły się tylko kolekcje), więc rowVersion zwrócony
    /// klientowi jest końcowy dla całego zapisu.
    /// </summary>
    public static void MarkForUpdate<TVersion>(CatalogDbContext db, TVersion version, byte[] claimedRowVersion)
        where TVersion : class, IWorkflowVersion
    {
        db.Entry(version).Property(nameof(IWorkflowVersion.RowVersion)).OriginalValue = claimedRowVersion;
        db.Entry(version).Property(nameof(IWorkflowVersion.Title)).IsModified = true;
    }
}
